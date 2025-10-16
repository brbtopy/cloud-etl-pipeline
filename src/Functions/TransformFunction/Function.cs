using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SQS;
using Amazon.SQS.Model;
using Newtonsoft.Json;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace TransformFunction;

public class Function
{
    private readonly IAmazonS3 _s3Client;
    private readonly IAmazonSQS _sqsClient;
    private readonly string _curatedBucketName;
    private readonly string _loadQueueUrl;

    public Function()
    {
        _s3Client = new AmazonS3Client();
        _sqsClient = new AmazonSQSClient();
        _curatedBucketName = Environment.GetEnvironmentVariable("CURATED_BUCKET_NAME") ?? throw new InvalidOperationException("CURATED_BUCKET_NAME environment variable is required");
        _loadQueueUrl = Environment.GetEnvironmentVariable("LOAD_QUEUE_URL") ?? throw new InvalidOperationException("LOAD_QUEUE_URL environment variable is required");
    }

    public async Task<string> FunctionHandler(SQSEvent evt, ILambdaContext context)
    {
        var correlationId = Guid.NewGuid().ToString();
        context.Logger.LogInformation($"Processing {evt.Records.Count} SQS messages. CorrelationId: {correlationId}");

        var processedCount = 0;
        var errors = new List<string>();

        foreach (var record in evt.Records)
        {
            try
            {
                var jobMessage = JsonConvert.DeserializeObject<dynamic>(record.Body);
                var bucketName = (string)jobMessage?.BucketName ?? "unknown";
                var objectKey = (string)jobMessage?.ObjectKey ?? "unknown";
                var idempotencyKey = (string)jobMessage?.IdempotencyKey ?? Guid.NewGuid().ToString();

                context.Logger.LogInformation($"Processing {bucketName}/{objectKey}");

                // Download and validate the file
                var getObjectRequest = new GetObjectRequest
                {
                    BucketName = bucketName,
                    Key = objectKey
                };

                using var response = await _s3Client.GetObjectAsync(getObjectRequest);
                using var reader = new StreamReader(response.ResponseStream);
                var content = await reader.ReadToEndAsync();

                // Basic validation - check if it's valid JSON
                try
                {
                    JsonConvert.DeserializeObject(content);
                }
                catch (JsonException)
                {
                    // If not JSON, assume it's CSV or other format - for now just pass through
                    context.Logger.LogInformation($"File {objectKey} is not JSON, passing through as-is");
                }

                // Create curated output key
                var curatedKey = $"curated/{DateTime.UtcNow:yyyy/MM/dd}/{Path.GetFileName(objectKey)}";

                // Upload to curated bucket
                var putObjectRequest = new PutObjectRequest
                {
                    BucketName = _curatedBucketName,
                    Key = curatedKey,
                    ContentBody = content,
                    ContentType = response.Headers.ContentType
                };
                
                putObjectRequest.Metadata.Add("OriginalBucket", bucketName);
                putObjectRequest.Metadata.Add("OriginalKey", objectKey);
                putObjectRequest.Metadata.Add("IdempotencyKey", idempotencyKey);
                putObjectRequest.Metadata.Add("ProcessedAt", DateTime.UtcNow.ToString("O"));

                await _s3Client.PutObjectAsync(putObjectRequest);
                processedCount++;

                context.Logger.LogInformation($"Successfully processed {bucketName}/{objectKey} -> {_curatedBucketName}/{curatedKey}");

                // Send message to Load queue
                var loadMessage = new
                {
                    CorrelationId = correlationId,
                    IdempotencyKey = idempotencyKey,
                    BucketName = _curatedBucketName,
                    ObjectKey = curatedKey
                };

                var sendMessageRequest = new SendMessageRequest
                {
                    QueueUrl = _loadQueueUrl,
                    MessageBody = JsonConvert.SerializeObject(loadMessage)
                };

                await _sqsClient.SendMessageAsync(sendMessageRequest);
                context.Logger.LogInformation($"Sent message to Load queue for {curatedKey}");
            }
            catch (Exception ex)
            {
                var error = $"Failed to process message {record.MessageId}: {ex.Message}";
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

        context.Logger.LogInformation($"Transform completed. {JsonConvert.SerializeObject(result)}");
        return JsonConvert.SerializeObject(result);
    }
}
