using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using Amazon.S3;
using Amazon.S3.Model;
using Newtonsoft.Json;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace LoadFunction;

public class Function
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _analyticsBucketName;

    public Function()
    {
        _s3Client = new AmazonS3Client();
        _analyticsBucketName = Environment.GetEnvironmentVariable("ANALYTICS_BUCKET_NAME") ?? throw new InvalidOperationException("ANALYTICS_BUCKET_NAME environment variable is required");
    }

    public async Task<string> FunctionHandler(SQSEvent evt, ILambdaContext context)
    {
        var correlationId = Guid.NewGuid().ToString();
        context.Logger.LogInformation($"Processing {evt.Records.Count} SQS messages for load. CorrelationId: {correlationId}");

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

                context.Logger.LogInformation($"Loading {bucketName}/{objectKey} to analytics");

                // Download the curated file
                var getObjectRequest = new GetObjectRequest
                {
                    BucketName = bucketName,
                    Key = objectKey
                };

                using var response = await _s3Client.GetObjectAsync(getObjectRequest);
                using var reader = new StreamReader(response.ResponseStream);
                var content = await reader.ReadToEndAsync();

                // Create analytics output key with partitioning
                var fileName = Path.GetFileName(objectKey);
                var analyticsKey = $"analytics/{DateTime.UtcNow:yyyy/MM/dd}/{fileName}";

                // Upload to analytics bucket
                var putObjectRequest = new PutObjectRequest
                {
                    BucketName = _analyticsBucketName,
                    Key = analyticsKey,
                    ContentBody = content,
                    ContentType = response.Headers.ContentType
                };
                
                putObjectRequest.Metadata.Add("OriginalBucket", bucketName);
                putObjectRequest.Metadata.Add("OriginalKey", objectKey);
                putObjectRequest.Metadata.Add("IdempotencyKey", idempotencyKey);
                putObjectRequest.Metadata.Add("LoadedAt", DateTime.UtcNow.ToString("O"));
                putObjectRequest.Metadata.Add("PartitionDate", DateTime.UtcNow.ToString("yyyy-MM-dd"));

                await _s3Client.PutObjectAsync(putObjectRequest);
                processedCount++;

                context.Logger.LogInformation($"Successfully loaded {bucketName}/{objectKey} -> {_analyticsBucketName}/{analyticsKey}");
            }
            catch (Exception ex)
            {
                var error = $"Failed to load message {record.MessageId}: {ex.Message}";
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

        context.Logger.LogInformation($"Load completed. {JsonConvert.SerializeObject(result)}");
        return JsonConvert.SerializeObject(result);
    }
}
