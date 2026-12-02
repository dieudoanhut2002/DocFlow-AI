param(
    [string]$BaseUrl = "http://localhost:5188",
    [int]$Requests = 50
)

Write-Host "Running lightweight concurrency smoke load test against $BaseUrl ($Requests requests)..."
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$results = 1..$Requests | ForEach-Object -Parallel {
    try {
        $resp = Invoke-WebRequest -Uri "$using:BaseUrl/health" -UseBasicParsing -TimeoutSec 10
        [int]$resp.StatusCode
    } catch {
        0
    }
} -ThrottleLimit 10
$sw.Stop()

$ok = ($results | Where-Object { $_ -eq 200 }).Count
Write-Host "Completed $Requests requests in $($sw.ElapsedMilliseconds) ms. Success (HTTP 200): $ok / $Requests"
