# Cloud-Native ETL Service

A serverless, event-driven ETL pipeline built with C#/.NET and AWS Lambda.

## Architecture

- **Ingest Stage**: S3 trigger → Lambda validates metadata → SQS queue
- **Transform Stage**: SQS consumer → Schema validation → Curated S3 output
- **Load Stage**: Process curated data → Partitioned analytics output

## Tech Stack

- **.NET 8**: Lambda functions
- **AWS Lambda**: Serverless compute
- **AWS S3**: Data lake (bronze/silver/gold)
- **AWS SQS**: Queue for decoupling stages
- **AWS CDK**: Infrastructure as Code
- **xUnit + Moq**: Testing
- **GitHub Actions**: CI/CD

## Project Structure

```
cloud-etl/
├── src/
│   └── Functions/
│       ├── IngestFunction/     # S3 event handler
│       ├── TransformFunction/  # Data transformation
│       ├── LoadFunction/       # Analytics loader
│       └── Shared/             # Common utilities
├── infrastructure/             # AWS CDK stacks
├── schemas/                    # JSON schemas
├── tests/                      # xUnit tests
└── CONTEXT.md                  # Detailed context
```

## Getting Started

### Prerequisites

- .NET 8 SDK
- AWS CLI configured with appropriate permissions
- Node.js (for CDK)
- AWS CDK CLI: `npm install -g aws-cdk`

### Complete Setup Guide

#### Step-by-Step Setup (Based on Real Experience)

**Step 1: Prerequisites Setup**

```bash
# 1. Install .NET 8 SDK
# Download from: https://dotnet.microsoft.com/download/dotnet/8.0

# 2. Install AWS CLI
# Download from: https://aws.amazon.com/cli/

# 3. Configure AWS CLI
aws configure
# Enter your AWS Access Key ID, Secret Access Key, Region (e.g., eu-west-2), and output format (json)

# 4. Install Node.js (for CDK)
# Download from: https://nodejs.org/

# 5. Install AWS CDK CLI
npm install -g aws-cdk

# 6. Verify installations
dotnet --version
aws --version
cdk --version
```

**Step 2: Build and Deploy (Exact Commands That Work)**

```bash
# 1. Build the solution
dotnet build

# 2. Publish all Lambda functions (run these one by one)
dotnet publish src/Functions/IngestFunction/IngestFunction.csproj -c Release -r linux-x64 --self-contained false -o src/Functions/IngestFunction/bin/Release/net8.0/publish
dotnet publish src/Functions/TransformFunction/TransformFunction.csproj -c Release -r linux-x64 --self-contained false -o src/Functions/TransformFunction/bin/Release/net8.0/publish
dotnet publish src/Functions/LoadFunction/LoadFunction.csproj -c Release -r linux-x64 --self-contained false -o src/Functions/LoadFunction/bin/Release/net8.0/publish

# 3. Navigate to CDK directory
cd infrastructure/CloudETL.CDK

# 4. Bootstrap CDK (creates assets bucket)
cdk bootstrap

# 5. Deploy infrastructure (with auto-approval)
cdk deploy --require-approval never

# 6. Return to project root
cd ../..
```

**Step 3: Test the Pipeline**

```bash
# 1. Upload test file (use actual bucket name from deployment output)
aws s3 cp tests/sample-events/test-data.json s3://cloud-etl-raw-853519595087-eu-west-2/test-$(Get-Date -Format "yyyyMMdd-HHmmss").json

# 2. Monitor execution (run these separately)
aws logs tail /aws/lambda/cloud-etl-ingest --since 2m
aws logs tail /aws/lambda/cloud-etl-transform --since 2m  
aws logs tail /aws/lambda/cloud-etl-load --since 2m

# 3. Verify results
aws s3 ls s3://cloud-etl-curated-853519595087-eu-west-2/curated/ --recursive
aws s3 ls s3://cloud-etl-analytics-853519595087-eu-west-2/analytics/ --recursive
```

#### Alternative: Quick Deploy (If You Know the Steps)

```bash
# Build the solution
dotnet build

# Publish Lambda functions (required for CDK deployment)
dotnet publish src/Functions/IngestFunction/IngestFunction.csproj -c Release -r linux-x64 --self-contained false -o src/Functions/IngestFunction/bin/Release/net8.0/publish
dotnet publish src/Functions/TransformFunction/TransformFunction.csproj -c Release -r linux-x64 --self-contained false -o src/Functions/TransformFunction/bin/Release/net8.0/publish
dotnet publish src/Functions/LoadFunction/LoadFunction.csproj -c Release -r linux-x64 --self-contained false -o src/Functions/LoadFunction/bin/Release/net8.0/publish

# Navigate to CDK directory
cd infrastructure/CloudETL.CDK

# Bootstrap CDK (first time only - creates CDK assets bucket)
cdk bootstrap

# Deploy the infrastructure
cdk deploy --require-approval never

# Return to project root
cd ../..
```

#### 2. Get Resource Names (After Deployment)

```bash
# Get the actual bucket names created by CDK
aws cloudformation describe-stacks --stack-name CloudETLStack --query 'Stacks[0].Outputs'

# Or check S3 buckets directly
aws s3 ls | findstr cloud-etl

# Get SQS queue URLs
aws sqs list-queues --query 'QueueUrls[?contains(@, `cloud-etl`)]'
```

#### 2. Test the Pipeline

```bash
# Upload a test file to trigger the ETL pipeline
aws s3 cp tests/sample-events/test-data.json s3://cloud-etl-raw-853519595087-eu-west-2/test-$(Get-Date -Format "yyyyMMdd-HHmmss").json

# Monitor the pipeline execution (run these in separate terminals or sequentially)
aws logs tail /aws/lambda/cloud-etl-ingest --since 2m
aws logs tail /aws/lambda/cloud-etl-transform --since 2m
aws logs tail /aws/lambda/cloud-etl-load --since 2m
```

#### 3. Verify Results

```bash
# Check processed data in curated bucket
aws s3 ls s3://cloud-etl-curated-853519595087-eu-west-2/curated/ --recursive

# Check analytics data
aws s3 ls s3://cloud-etl-analytics-853519595087-eu-west-2/analytics/ --recursive
```

### Complete Cleanup

#### Option 1: CDK Destroy (Recommended)

**⚠️ Important**: Before running CDK destroy, run the cleanup script to handle S3 buckets with versioning:

```powershell
# First, run the cleanup script to delete versioned S3 buckets
.\cleanup-buckets.ps1
```

Then destroy the CDK stack:

```bash
cd infrastructure/CloudETL.CDK
cdk destroy --force
```

#### Option 2: Manual Cleanup (If needed)

If CDK destroy doesn't remove S3 buckets due to versioning:

```powershell
# Run the cleanup script to delete versioned buckets
powershell -ExecutionPolicy Bypass -File cleanup-buckets.ps1
```

#### Option 3: AWS Console Cleanup

1. Go to S3 Console → Empty all cloud-etl buckets (including versions)
2. Delete the buckets
3. Go to CloudFormation Console → Delete CloudETLStack if it exists
4. Go to Lambda Console → Delete any remaining cloud-etl functions
5. Go to SQS Console → Delete any remaining cloud-etl queues

### Troubleshooting

#### Common Issues

**Lambda Runtime Errors:**
- Ensure `GenerateRuntimeConfigurationFiles=true` is set in all `.csproj` files
- Republish functions after making changes
- Check CloudWatch logs: `aws logs tail /aws/lambda/cloud-etl-ingest --since 2m`

**S3 Bucket Not Found:**
- Check the correct account ID and region in bucket names
- Verify AWS CLI credentials are configured: `aws sts get-caller-identity`
- List buckets: `aws s3 ls | findstr cloud-etl`

**Pipeline Not Processing:**
- Check CloudWatch logs for Lambda execution errors
- Verify SQS queue permissions
- Ensure test files are valid JSON
- Check queue depths: `aws sqs get-queue-attributes --queue-url <queue-url> --attribute-names ApproximateNumberOfMessages`

**CDK Bootstrap Issues:**
- First time setup: `cdk bootstrap` creates the assets bucket
- If assets bucket is missing, CDK will recreate it automatically
- Check CDK version: `cdk --version` (should be 2.x)
- **If bootstrap fails**: Manually create assets bucket: `aws s3 mb s3://cdk-hnb659fds-assets-{account}-{region} --region {region}`

**PowerShell Command Issues:**
- Use `;` instead of `&&` for command chaining in PowerShell
- Example: `cd infrastructure/CloudETL.CDK; cdk deploy` instead of `cd infrastructure/CloudETL.CDK && cdk deploy`
- Or run commands separately: `cd infrastructure/CloudETL.CDK` then `cdk deploy`

**Permission Issues:**
- Ensure AWS credentials have sufficient permissions for S3, Lambda, SQS, CloudFormation
- Test with: `aws sts get-caller-identity`

#### Debug Commands

```bash
# Check SQS queue depths
aws sqs get-queue-attributes --queue-url $(aws sqs get-queue-url --queue-name cloud-etl-transform-queue --query 'QueueUrl' --output text) --attribute-names ApproximateNumberOfMessages

# List all resources
aws s3 ls | findstr cloud-etl
aws sqs list-queues --query 'QueueUrls[?contains(@, `cloud-etl`)]'
aws lambda list-functions --query 'Functions[?contains(FunctionName, `cloud-etl`)].FunctionName'
```

## Data Flow

1. **Bronze (Raw)**: Files dropped to S3 raw bucket
2. **Silver (Curated)**: Validated and transformed data
3. **Gold (Analytics)**: Partitioned, optimized data

## Milestones Completed ✅

### Phase 1: Core Pipeline (COMPLETE)
- ✅ **Milestone 1-4**: Repo bootstrap with solution and projects
- ✅ **Milestone 2**: Ingest stage with S3 trigger and SQS
- ✅ **Milestone 3**: Transform stage with schema validation
- ✅ **Milestone 4**: Load stage with partitioning
- ✅ **Fix**: Lambda runtime configuration for proper .NET deployment
- ✅ **Verified**: End-to-end pipeline processing (~10 seconds)

**Current Status**: Working ETL pipeline processing JSON files through bronze → silver → gold data lake layers.

## Next Milestone: Idempotency & Data Quality (Milestone 5)

According to CONTEXT.md, the next phase focuses on:

### 5.1 DynamoDB Idempotency Table
- [ ] Create DynamoDB table in CDK with partition key `IdempotencyKey` (String)
- [ ] Add TTL attribute for windowed deduplication (e.g., 7-day retention)
- [ ] Grant read/write permissions to Transform and Load Lambdas
- [ ] Implement conditional write logic in Transform/Load to check for duplicates
- [ ] Add environment variable for DynamoDB table name

**Acceptance Criteria:**
- Uploading the same file twice should not create duplicate outputs in curated/analytics
- DynamoDB contains records of processed files with timestamps
- Replay scenarios handled gracefully

### 5.2 Data Quality Checks
- [ ] Add schema validation in TransformFunction using JSON Schema
- [ ] Implement data quality rules (null checks, range validation, format checks)
- [ ] Emit custom CloudWatch metrics for DQ failures
- [ ] Route DQ failures to DLQ with structured error messages
- [ ] Add DQ metrics to Transform output logs

**Acceptance Criteria:**
- Invalid JSON schema triggers DLQ routing
- DQ metrics visible in CloudWatch
- Failed records include error details for debugging

### 5.3 Enhanced Error Handling
- [ ] Configure SQS Dead Letter Queue redrive policy for Transform queue
- [ ] Add retry logic with exponential backoff
- [ ] Create DLQ reprocessor Lambda for manual replay
- [ ] Add CloudWatch alarm for DLQ depth > 0

**Acceptance Criteria:**
- Failed messages move to DLQ after 3 retries
- DLQ alarm triggers on message arrival
- Reprocessor Lambda successfully replays DLQ messages

## Testing

### Automated Testing
Run the automated test suite to validate the ETL pipeline:

```powershell
# Quick infrastructure and function testing (2 minutes)
.\test-basic.ps1

# The test validates:
# - All AWS resources are accessible
# - Lambda functions are deployed and executable
# - Data can be uploaded and processed
# - CloudWatch logs are accessible
```

### Manual Testing

#### End-to-End Pipeline Test

```bash
# 1. Upload a test file
aws s3 cp tests/sample-events/test-data.json s3://cloud-etl-raw-{account}-{region}/test-$(Get-Date -Format "yyyyMMdd-HHmmss").json

# 2. Monitor the pipeline execution
aws logs tail /aws/lambda/cloud-etl-ingest --since 2m --follow
aws logs tail /aws/lambda/cloud-etl-transform --since 2m --follow  
aws logs tail /aws/lambda/cloud-etl-load --since 2m --follow

# 3. Check SQS queue status
aws sqs get-queue-attributes --queue-url $(aws sqs get-queue-url --queue-name cloud-etl-transform-queue --query 'QueueUrl' --output text) --attribute-names ApproximateNumberOfMessages,ApproximateNumberOfMessagesNotVisible

# 4. Verify processed data
aws s3 ls s3://cloud-etl-curated-{account}-{region}/curated/ --recursive
aws s3 ls s3://cloud-etl-analytics-{account}-{region}/analytics/ --recursive
```

#### Performance Testing

```bash
# Upload multiple files to test concurrent processing
for i in {1..5}; do
  aws s3 cp tests/sample-events/test-data.json s3://cloud-etl-raw-{account}-{region}/test-batch-$i-$(Get-Date -Format "yyyyMMdd-HHmmss").json
done

# Monitor queue depths
aws sqs get-queue-attributes --queue-url $(aws sqs get-queue-url --queue-name cloud-etl-transform-queue --query 'QueueUrl' --output text) --attribute-names ApproximateNumberOfMessages
aws sqs get-queue-attributes --queue-url $(aws sqs get-queue-url --queue-name cloud-etl-load-queue --query 'QueueUrl' --output text) --attribute-names ApproximateNumberOfMessages
```

#### Error Testing

```bash
# Test with invalid JSON to trigger error handling
echo '{"invalid": json}' | aws s3 cp - s3://cloud-etl-raw-{account}-{region}/invalid-test.json

# Check DLQ for failed messages
aws sqs get-queue-attributes --queue-url $(aws sqs get-queue-url --queue-name cloud-etl-transform-dlq --query 'QueueUrl' --output text) --attribute-names ApproximateNumberOfMessages
```

## Future Milestones (After Milestone 5)

### Milestone 6: Observability & Alarms
- Add CloudWatch Embedded Metric Format (EMF) for custom metrics
- Enable AWS X-Ray tracing on all Lambdas
- Create CloudWatch dashboards for pipeline monitoring
- Set up CloudWatch alarms for error rates, DLQ depth, latency

### Milestone 7: CI/CD Pipeline
- Implement GitHub Actions workflow for PR validation
- Add automated testing on pull requests
- Set up automated deployment to dev environment
- Add manual approval gates for staging/prod deployments

### Milestone 8: Cost Management & Hardening
- Add resource tagging (Project, Env, Owner, CostCenter)
- Configure AWS Budgets with alerts
- Add Lambda concurrency limits
- Implement S3 lifecycle rules for cost optimization
- Review and tighten IAM policies (least privilege)

## License

MIT

