# Quality gate for the lab. Runs every gate and exits non-zero if any gate fails.
# Gates whose inputs do not exist yet are reported as SKIPPED, never as PASSED.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

$results = [ordered]@{}

function Invoke-Gate {
    param([string]$Name, [scriptblock]$Action)
    Write-Host "== $Name"
    $global:LASTEXITCODE = 0
    & $Action
    if ($LASTEXITCODE -eq 0) { $results[$Name] = 'PASSED' } else { $results[$Name] = 'FAILED' }
}

function Skip-Gate {
    param([string]$Name, [string]$Reason)
    Write-Host "== $Name"
    Write-Host "SKIPPED: $Reason"
    $results[$Name] = "SKIPPED ($Reason)"
}

Invoke-Gate 'dotnet format' { dotnet format SreLab.sln --verify-no-changes }

Invoke-Gate 'dotnet build (warnings as errors)' { dotnet build SreLab.sln -c Release -warnaserror --nologo }

$testProjects = @(Get-ChildItem -Path tests -Filter *.csproj -Recurse -ErrorAction SilentlyContinue)
if ($testProjects.Count -gt 0) {
    Invoke-Gate 'dotnet test' { dotnet test SreLab.sln -c Release --nologo }
} else {
    Skip-Gate 'dotnet test' 'no test projects under tests/'
}

if (Test-Path 'infra\main.bicep') {
    Invoke-Gate 'bicep build and lint' {
        az bicep build --file infra\main.bicep --stdout | Out-Null
        if ($LASTEXITCODE -eq 0) { az bicep lint --file infra\main.bicep }
    }
} else {
    Skip-Gate 'bicep build and lint' 'infra/main.bicep not present yet'
}

if (Test-Path 'docker-compose.yml') {
    Invoke-Gate 'docker compose config' { docker compose -f docker-compose.yml config --quiet }
} else {
    Skip-Gate 'docker compose config' 'docker-compose.yml not present yet'
}

Invoke-Gate 'secret and stub scan' {
    $paths = @('src', 'tests', 'infra', 'scripts') | Where-Object { Test-Path $_ }
    $hits = Get-ChildItem -Path $paths -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' -and $_.Name -notlike 'verify.*' } |
        Select-String -Pattern 'TODO|NotImplementedException|AccountKey=|SharedAccessKey=|left as an exercise'
    if ($hits) {
        $hits | ForEach-Object { Write-Host "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
        $global:LASTEXITCODE = 1
    } else {
        $global:LASTEXITCODE = 0
    }
}

Write-Host ''
Write-Host '== Summary'
foreach ($name in $results.Keys) { Write-Host ("{0,-40} {1}" -f $name, $results[$name]) }

if ($results.Values -contains 'FAILED') { exit 1 }
exit 0
