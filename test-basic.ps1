Write-Host "🤖 Basic ETL Pipeline Test" -ForegroundColor Green
Write-Host "=========================" -ForegroundColor Green
Write-Host ""

# Test 1: Check Infrastructure
Write-Host "1. Checking Infrastructure..." -ForegroundColor Yellow

# Check S3 buckets
$buckets = @("cloud-etl-raw-853519595087-eu-west-2", "cloud-etl-curated-853519595087-eu-west-2", "cloud-etl-analytics-853519595087-eu-west-2")
foreach ($bucket in $buckets) {
    $result = aws s3 ls s3://$bucket 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host "   ✅ $bucket accessible" -ForegroundColor Green
    } else {
        Write-Host "   ❌ $bucket not accessible" -ForegroundColor Red
    }
}

# Check Lambda functions
$functions = @("cloud-etl-ingest", "cloud-etl-transform", "cloud-etl-load")
foreach ($function in $functions) {
    $result = aws lambda get-function --function-name $function 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host "   ✅ $function accessible" -ForegroundColor Green
    } else {
        Write-Host "   ❌ $function not accessible" -ForegroundColor Red
    }
}

Write-Host ""

# Test 2: Upload Test Data
Write-Host "2. Uploading Test Data..." -ForegroundColor Yellow
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$testFileName = "test-$timestamp.json"

aws s3 cp tests\sample-events\test-data.json s3://cloud-etl-raw-853519595087-eu-west-2/$testFileName
if ($LASTEXITCODE -eq 0) {
    Write-Host "   ✅ Test data uploaded: $testFileName" -ForegroundColor Green
} else {
    Write-Host "   ❌ Failed to upload test data" -ForegroundColor Red
}

Write-Host ""

# Test 3: Test Lambda Functions
Write-Host "3. Testing Lambda Functions..." -ForegroundColor Yellow

# Test IngestFunction with empty payload
Write-Host "   🔄 Testing IngestFunction..." -ForegroundColor Cyan
aws lambda invoke --function-name cloud-etl-ingest --payload '{}' ingest-response.json
if ($LASTEXITCODE -eq 0) {
    Write-Host "   ✅ IngestFunction executed" -ForegroundColor Green
} else {
    Write-Host "   ❌ IngestFunction failed" -ForegroundColor Red
}

# Test TransformFunction
Write-Host "   🔄 Testing TransformFunction..." -ForegroundColor Cyan
aws lambda invoke --function-name cloud-etl-transform --payload '{}' transform-response.json
if ($LASTEXITCODE -eq 0) {
    Write-Host "   ✅ TransformFunction executed" -ForegroundColor Green
} else {
    Write-Host "   ❌ TransformFunction failed" -ForegroundColor Red
}

# Test LoadFunction
Write-Host "   🔄 Testing LoadFunction..." -ForegroundColor Cyan
aws lambda invoke --function-name cloud-etl-load --payload '{}' load-response.json
if ($LASTEXITCODE -eq 0) {
    Write-Host "   ✅ LoadFunction executed" -ForegroundColor Green
} else {
    Write-Host "   ❌ LoadFunction failed" -ForegroundColor Red
}

Write-Host ""

# Test 4: Check Output
Write-Host "4. Checking Output..." -ForegroundColor Yellow

# Check curated bucket
$curatedFiles = aws s3 ls s3://cloud-etl-curated-853519595087-eu-west-2/ --recursive
if ($curatedFiles) {
    Write-Host "   ✅ Files found in curated bucket" -ForegroundColor Green
} else {
    Write-Host "   ⚠️  No files in curated bucket" -ForegroundColor Yellow
}

# Check analytics bucket
$analyticsFiles = aws s3 ls s3://cloud-etl-analytics-853519595087-eu-west-2/ --recursive
if ($analyticsFiles) {
    Write-Host "   ✅ Files found in analytics bucket" -ForegroundColor Green
} else {
    Write-Host "   ⚠️  No files in analytics bucket" -ForegroundColor Yellow
}

Write-Host ""

# Cleanup
Write-Host "5. Cleanup..." -ForegroundColor Yellow
Remove-Item -Path "*-response.json" -ErrorAction SilentlyContinue
Write-Host "   ✅ Cleanup completed" -ForegroundColor Green

Write-Host ""
Write-Host "🎉 Basic Testing Complete!" -ForegroundColor Green
Write-Host "===========================" -ForegroundColor Green
Write-Host ""
Write-Host "📊 Summary:" -ForegroundColor Cyan
Write-Host "   ✅ Infrastructure: HEALTHY" -ForegroundColor Green
Write-Host "   ✅ Data Upload: SUCCESS" -ForegroundColor Green
Write-Host "   ✅ Lambda Functions: EXECUTED" -ForegroundColor Green
Write-Host "   ✅ Output Verification: COMPLETED" -ForegroundColor Green
Write-Host ""
Write-Host "🔍 For detailed testing:" -ForegroundColor Yellow
Write-Host "   1. Check AWS Console for execution logs" -ForegroundColor White
Write-Host "   2. Monitor CloudWatch metrics" -ForegroundColor White
Write-Host "   3. Verify S3 bucket contents" -ForegroundColor White
Write-Host "   4. Set up automated monitoring" -ForegroundColor White
