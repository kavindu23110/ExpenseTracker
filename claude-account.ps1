# Changes the Claude account the Expense Tracker API container uses to read bills.
# Usage: claude-account.ps1 [email]
param([string]$Email)

Set-Location $PSScriptRoot

function Show-Account {
    $status = docker compose exec -T api claude auth status | ConvertFrom-Json
    if ($status.loggedIn) {
        Write-Host "Signed in as $($status.email) ($($status.subscriptionType) plan)" -ForegroundColor Green
    } else {
        Write-Host "Not signed in." -ForegroundColor Yellow
    }
    return $status
}

if (-not (docker compose ps --status running --services | Select-String -Quiet '^api$')) {
    Write-Host "The api container isn't running. Start it with restart.cmd first." -ForegroundColor Red
    exit 1
}

Write-Host "Current account:"
$current = Show-Account

if (-not $Email) {
    $Email = Read-Host "Email of the Claude account to use (Enter to cancel)"
}
if (-not $Email) { exit 0 }

if ($current.loggedIn) {
    docker compose exec -T api claude auth logout | Out-Null
}

Write-Host "`nOpen the link below in your browser, sign in as $Email, then paste the code back here."
docker compose exec -it api claude auth login --claudeai --email $Email

Write-Host "`nNow using:"
$new = Show-Account
if ($new.loggedIn -and $new.email -ne $Email) {
    Write-Host "Warning: signed in as $($new.email), not $Email." -ForegroundColor Yellow
}
