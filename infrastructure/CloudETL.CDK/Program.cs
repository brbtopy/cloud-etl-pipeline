using Amazon.CDK;
using Amazon.CDK.AWS.S3;
using Amazon.CDK.AWS.Lambda;
using Amazon.CDK.AWS.SQS;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.Lambda.EventSources;
using Amazon.CDK.AWS.S3.Notifications;
using Constructs;

namespace CloudETL.CDK
{
    public class CloudETLStack : Stack
    {
        public CloudETLStack(Constructs.Construct scope, string id, IStackProps props = null) : base(scope, id, props)
        {
            // S3 Buckets
            var rawBucket = new Bucket(this, "RawBucket", new BucketProps
            {
                BucketName = $"cloud-etl-raw-{this.Account}-{this.Region}",
                Versioned = true,
                BlockPublicAccess = BlockPublicAccess.BLOCK_ALL,
                Encryption = BucketEncryption.S3_MANAGED,
                LifecycleRules = new[]
                {
                    new LifecycleRule
                    {
                        Id = "DeleteIncompleteMultipartUploads",
                        AbortIncompleteMultipartUploadAfter = Duration.Days(1)
                    }
                }
            });

            var curatedBucket = new Bucket(this, "CuratedBucket", new BucketProps
            {
                BucketName = $"cloud-etl-curated-{this.Account}-{this.Region}",
                Versioned = true,
                BlockPublicAccess = BlockPublicAccess.BLOCK_ALL,
                Encryption = BucketEncryption.S3_MANAGED
            });

            var analyticsBucket = new Bucket(this, "AnalyticsBucket", new BucketProps
            {
                BucketName = $"cloud-etl-analytics-{this.Account}-{this.Region}",
                Versioned = true,
                BlockPublicAccess = BlockPublicAccess.BLOCK_ALL,
                Encryption = BucketEncryption.S3_MANAGED
            });

            // SQS Queues
            var transformQueue = new Queue(this, "TransformQueue", new QueueProps
            {
                QueueName = "cloud-etl-transform-queue",
                VisibilityTimeout = Duration.Minutes(5),
                RetentionPeriod = Duration.Days(14)
            });

            var transformDlq = new Queue(this, "TransformDLQ", new QueueProps
            {
                QueueName = "cloud-etl-transform-dlq",
                RetentionPeriod = Duration.Days(14)
            });

            var loadQueue = new Queue(this, "LoadQueue", new QueueProps
            {
                QueueName = "cloud-etl-load-queue",
                VisibilityTimeout = Duration.Minutes(5),
                RetentionPeriod = Duration.Days(14)
            });

            // Lambda Functions
            var ingestFunction = new Function(this, "IngestFunction", new FunctionProps
            {
                FunctionName = "cloud-etl-ingest",
                Runtime = Runtime.DOTNET_8,
                Handler = "IngestFunction::IngestFunction.Function::FunctionHandler",
                Code = Code.FromAsset("../../src/Functions/IngestFunction/bin/Release/net8.0/publish"),
                Timeout = Duration.Minutes(5),
                MemorySize = 256,
                Environment = new Dictionary<string, string>
                {
                    ["TRANSFORM_QUEUE_URL"] = transformQueue.QueueUrl
                }
            });

            var transformFunction = new Function(this, "TransformFunction", new FunctionProps
            {
                FunctionName = "cloud-etl-transform",
                Runtime = Runtime.DOTNET_8,
                Handler = "TransformFunction::TransformFunction.Function::FunctionHandler",
                Code = Code.FromAsset("../../src/Functions/TransformFunction/bin/Release/net8.0/publish"),
                Timeout = Duration.Minutes(5),
                MemorySize = 512,
                Environment = new Dictionary<string, string>
                {
                    ["CURATED_BUCKET_NAME"] = curatedBucket.BucketName,
                    ["LOAD_QUEUE_URL"] = loadQueue.QueueUrl
                }
            });

            var loadFunction = new Function(this, "LoadFunction", new FunctionProps
            {
                FunctionName = "cloud-etl-load",
                Runtime = Runtime.DOTNET_8,
                Handler = "LoadFunction::LoadFunction.Function::FunctionHandler",
                Code = Code.FromAsset("../../src/Functions/LoadFunction/bin/Release/net8.0/publish"),
                Timeout = Duration.Minutes(5),
                MemorySize = 256,
                Environment = new Dictionary<string, string>
                {
                    ["ANALYTICS_BUCKET_NAME"] = analyticsBucket.BucketName
                }
            });

            // IAM Permissions
            rawBucket.GrantRead(ingestFunction);
            // Permissions
            rawBucket.GrantRead(transformFunction); // Transform needs to read raw
            curatedBucket.GrantReadWrite(transformFunction);
            analyticsBucket.GrantReadWrite(loadFunction);
            curatedBucket.GrantRead(loadFunction); // Load needs to read curated
            transformQueue.GrantSendMessages(ingestFunction);
            transformQueue.GrantConsumeMessages(transformFunction);
            loadQueue.GrantSendMessages(transformFunction);
            loadQueue.GrantConsumeMessages(loadFunction);

            // S3 Event for Ingest Function - CDK v2 supports this!
            rawBucket.AddEventNotification(
                Amazon.CDK.AWS.S3.EventType.OBJECT_CREATED,
                new LambdaDestination(ingestFunction),
                new NotificationKeyFilter
                {
                    Suffix = ".json"
                }
            );

            // SQS Event for Transform Function
            transformFunction.AddEventSource(new SqsEventSource(transformQueue));

            // SQS Event for Load Function
            loadFunction.AddEventSource(new SqsEventSource(loadQueue));

            // Outputs
            new CfnOutput(this, "RawBucketName", new CfnOutputProps
            {
                Value = rawBucket.BucketName,
                Description = "Raw data bucket name"
            });

            new CfnOutput(this, "CuratedBucketName", new CfnOutputProps
            {
                Value = curatedBucket.BucketName,
                Description = "Curated data bucket name"
            });

            new CfnOutput(this, "AnalyticsBucketName", new CfnOutputProps
            {
                Value = analyticsBucket.BucketName,
                Description = "Analytics data bucket name"
            });
        }
    }

    class Program
    {
        public static void Main(string[] args)
        {
            var app = new App();
            
            new CloudETLStack(app, "CloudETLStack", new StackProps
            {
                Description = "Cloud-Native ETL Service Infrastructure"
            });

            app.Synth();
        }
    }
}