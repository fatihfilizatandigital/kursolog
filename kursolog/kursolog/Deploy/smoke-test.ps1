param(
    [Parameter(Mandatory = $true)]
    [string]$BaseUrl
)

$ErrorActionPreference = "Stop"

$endpoints = @(
    "/",
    "/Home/About",
    "/Home/Contact",
    "/Account/Login",
    "/Personel/Giris"
)

Write-Host "Smoke test basliyor: $BaseUrl"
foreach ($path in $endpoints) {
    $url = $BaseUrl.TrimEnd("/") + $path
    try {
        $resp = Invoke-WebRequest -Uri $url -Method GET -UseBasicParsing -TimeoutSec 20
        if ($resp.StatusCode -ge 200 -and $resp.StatusCode -lt 400) {
            Write-Host "[OK] $url -> $($resp.StatusCode)"
        }
        else {
            Write-Host "[FAIL] $url -> $($resp.StatusCode)"
            exit 1
        }
    }
    catch {
        Write-Host "[FAIL] $url -> $($_.Exception.Message)"
        exit 1
    }
}

Write-Host "Smoke test tamamlandi."
