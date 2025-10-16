# PowerShell script to completely delete versioned S3 buckets
param(
    [string[]]$BucketNames = @(
        "cloud-etl-raw-853519595087-eu-west-2",
        "cloud-etl-curated-853519595087-eu-west-2", 
        "cloud-etl-analytics-853519595087-eu-west-2"
    )
)

Write-Host "Starting S3 bucket cleanup..." -ForegroundColor Yellow

foreach ($bucket in $BucketNames) {
    Write-Host "`nProcessing bucket: $bucket" -ForegroundColor Cyan
    
    try {
        # Check if bucket exists
        $bucketExists = aws s3api head-bucket --bucket $bucket 2>$null
        if ($LASTEXITCODE -ne 0) {
            Write-Host "Bucket $bucket does not exist, skipping..." -ForegroundColor Green
            continue
        }
        
        Write-Host "Deleting all object versions from $bucket..." -ForegroundColor Yellow
        
        # Delete all object versions
        aws s3api list-object-versions --bucket $bucket --query 'Versions[].{Key:Key,VersionId:VersionId}' --output text | ForEach-Object {
            if ($_ -match '^([^\s]+)\s+(.+)$') {
                $key = $matches[1]
                $versionId = $matches[2]
                Write-Host "Deleting version: $key ($versionId)"
                aws s3api delete-object --bucket $bucket --key $key --version-id $versionId
            }
        }
        
        # Delete all delete markers
        aws s3api list-object-versions --bucket $bucket --query 'DeleteMarkers[].{Key:Key,VersionId:VersionId}' --output text | ForEach-Object {
            if ($_ -match '^([^\s]+)\s+(.+)$') {
                $key = $matches[1]
                $versionId = $matches[2]
                Write-Host "Deleting marker: $key ($versionId)"
                aws s3api delete-object --bucket $bucket --key $key --version-id $versionId
            }
        }
        
        # Now delete the bucket
        Write-Host "Deleting bucket: $bucket" -ForegroundColor Yellow
        aws s3api delete-bucket --bucket $bucket
        
        if ($LASTEXITCODE -eq 0) {
            Write-Host "✅ Successfully deleted bucket: $bucket" -ForegroundColor Green
        } else {
            Write-Host "❌ Failed to delete bucket: $bucket" -ForegroundColor Red
        }
        
    } catch {
        Write-Host "❌ Error processing bucket $bucket : $($_.Exception.Message)" -ForegroundColor Red
    }
}

Write-Host "`nBucket cleanup completed!" -ForegroundColor Yellow


