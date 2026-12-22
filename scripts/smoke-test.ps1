<#
.SYNOPSIS
    End-to-end smoke test for the local compose stack.
.DESCRIPTION
    Seeds stock on inventory-api, places an order through gateway-api, waits for
    fulfillment-worker to mark it fulfilled, then replays the same Idempotency-Key
    and checks that the same order id is returned. Exits non-zero on any failure.
#>
[CmdletBinding()]
param(
    [string]$GatewayUrl = 'http://localhost:18081',
    [string]$InventoryUrl = 'http://localhost:18083',
    [int]$TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'

function Assert-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) {
        throw "Smoke test failed: $Message"
    }
    Write-Host "PASS  $Message"
}

$sku = 'SMOKE-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$idempotencyKey = [guid]::NewGuid().ToString()
$orderBody = @{
    customerId = 'smoke-customer'
    items      = @(@{ sku = $sku; quantity = 2; unitPriceCents = 1500 })
} | ConvertTo-Json -Depth 5

$stock = Invoke-RestMethod -Method Put -Uri "$InventoryUrl/stock/$sku" -TimeoutSec 30 `
    -ContentType 'application/json' -Body (@{ available = 10 } | ConvertTo-Json)
Assert-Condition ($null -ne $stock) "stock seeded for $sku"

$headers = @{ 'Idempotency-Key' = $idempotencyKey }
$first = Invoke-RestMethod -Method Post -Uri "$GatewayUrl/orders" -Headers $headers -TimeoutSec 30 `
    -ContentType 'application/json' -Body $orderBody
Assert-Condition (-not [string]::IsNullOrWhiteSpace($first.id)) "order accepted with id $($first.id)"

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$status = $null
do {
    Start-Sleep -Seconds 2
    $current = Invoke-RestMethod -Method Get -Uri "$GatewayUrl/orders/$($first.id)" -TimeoutSec 10
    $status = $current.status
} while ($status -ne 'fulfilled' -and (Get-Date) -lt $deadline)
Assert-Condition ($status -eq 'fulfilled') "order $($first.id) reached fulfilled (last status: $status)"

$replay = Invoke-RestMethod -Method Post -Uri "$GatewayUrl/orders" -Headers $headers -TimeoutSec 30 `
    -ContentType 'application/json' -Body $orderBody
Assert-Condition ($replay.id -eq $first.id) "replayed Idempotency-Key returns the same order id"

Write-Host 'Smoke test passed.'
