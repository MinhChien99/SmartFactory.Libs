param(
    [Parameter(Mandatory = $true)]
    [string]$AppSolutionDir,

    [string[]]$Libraries = @("SmartFactory.Common", "SmartFactory.Plc"),

    [switch]$Pull
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

function Find-GitExe {
    $cmd = Get-Command git -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $candidates = @(
        "C:\Program Files\Git\cmd\git.exe",
        "C:\Program Files (x86)\Git\cmd\git.exe",
        "C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe",
        "C:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe",
        "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe"
    )
    foreach ($p in $candidates) {
        if (Test-Path $p) { return $p }
    }
    throw "Khong tim thay git.exe tren may."
}

if (-not (Test-Path $AppSolutionDir)) {
    throw "Thu muc du an khong ton tai: $AppSolutionDir"
}

if ($Pull) {
    $git = Find-GitExe
    Push-Location $repoRoot
    try {
        & $git pull origin main
        if ($LASTEXITCODE -ne 0) { throw "git pull that bai." }
    } finally {
        Pop-Location
    }
}

foreach ($lib in $Libraries) {
    $src = Join-Path $repoRoot $lib
    $dst = Join-Path $AppSolutionDir $lib
    if (-not (Test-Path $src)) {
        Write-Host "[Bo qua] Khong tim thay $src trong kho thu vien" -ForegroundColor Yellow
        continue
    }
    Write-Host "[Sync] $src -> $dst" -ForegroundColor Cyan
    robocopy $src $dst /MIR /XD bin obj .vs /XF *.user *.suo | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "Robocopy loi voi ma $LASTEXITCODE khi sync $lib"
    }
}

Write-Host "[OK] Da cap nhat thu vien moi nhat vao $AppSolutionDir" -ForegroundColor Green
