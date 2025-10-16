using Amazon.Lambda.Core;
using Amazon.Lambda.S3Events;
using Amazon.S3;
using Amazon.SQS;
using Amazon.SQS.Model;
using Newtonsoft.Json;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace IngestFunction;

public class Function
{
    private readonly IAmazonS3 _s3Client;
    private readonly IAmazonSQS _sqsClient;
    private readonly string _queueUrl;

    public Function()
    {
        _s3Client = new AmazonS3Client();
        _sqsClient = new AmazonSQSClient();
        _queueUrl = Environment.GetEnvironmentVariable("TRANSFORM_QUEUE_URL") ?? throw new InvalidOperationException("TRANSFORM_QUEUE_URL environment variable is required");
    }

    public async Task<string> FunctionHandler(S3Event evt, ILambdaContext context)
    {
        var correlationId = Guid.NewGuid().ToString();
        context.Logger.LogInformation($"Processing {evt.Records.Count} S3 events. CorrelationId: {correlationId}");

        var processedCount = 0;
        var errors = new List<string>();

        foreach (var record in evt.Records)
        {
            try
            {
                var bucketName = record.S3.Bucket.Name;
                var objectKey = record.S3.Object.Key;
                var etag = record.S3.Object.ETag ?? "unknown";

                // Create idempotency key
                var idempotencyKey = $"{bucketName}#{objectKey}#{etag}";

                // Create job message
                var jobMessage = new
                {
                    CorrelationId = correlationId,
                    IdempotencyKey = idempotencyKey,
                    BucketName = bucketName,
                    ObjectKey = objectKey,
                    ETag = etag,
                    EventTime = record.EventTime,
                    EventName = record.EventName
                };

                // Send to SQS
                var sendMessageRequest = new SendMessageRequest
                {
                    QueueUrl = _queueUrl,
                    MessageBody = JsonConvert.SerializeObject(jobMessage),
                    MessageAttributes = new Dictionary<string, MessageAttributeValue>
                    {
                        ["CorrelationId"] = new MessageAttributeValue
                        {
                            StringValue = correlationId,
                            DataType = "String"
                        },
                        ["IdempotencyKey"] = new MessageAttributeValue
                        {
                            StringValue = idempotencyKey,
                            DataType = "String"
                        }
                    }
                };

                await _sqsClient.SendMessageAsync(sendMessageRequest);
                processedCount++;

                context.Logger.LogInformation($"Sent job to queue for {bucketName}/{objectKey}. IdempotencyKey: {idempotencyKey}");
            }
            catch (Exception ex)
            {
                var error = $"Failed to process {record.S3.Bucket.Name}/{record.S3.Object.Key}: {ex.Message}";
                context.Logger.LogError(error);
                errors.Add(error);
            }
        }

        var result = new
        {
            CorrelationId = correlationId,
            ProcessedCount = processedCount,
            ErrorCount = errors.Count,
            Errors = errors
        };

        context.Logger.LogInformation($"Ingest completed. {JsonConvert.SerializeObject(result)}");
        return JsonConvert.SerializeObject(result);
    }
}
