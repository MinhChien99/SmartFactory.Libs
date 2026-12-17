param(
    [Parameter(Mandatory = $true)]
    [string]$AppSolutionDir,

    [string[]]$Libraries = @("SmartFactory.Common", "SmartFactory.Plc"),

    [string]$CommitMessage = "",

    [switch]$Push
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

foreach ($lib in $Libraries) {
    $src = Join-Path $AppSolutionDir $lib
    $dst = Join-Path $repoRoot $lib
    if (-not (Test-Path $src)) {
        Write-Host "[Bo qua] Khong tim thay $src" -ForegroundColor Yellow
        continue
    }
    Write-Host "[Sync] $src -> $dst" -ForegroundColor Cyan
    robocopy $src $dst /MIR /XD bin obj .vs /XF *.user *.suo | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "Robocopy loi voi ma $LASTEXITCODE khi sync $lib"
    }
}

$git = Find-GitExe
Push-Location $repoRoot
try {
    & $git status -s
    if (-not [string]::IsNullOrWhiteSpace($CommitMessage)) {
        & $git add -A
        $changes = & $git status --porcelain
        if ($changes) {
            & $git commit -m $CommitMessage
            if ($LASTEXITCODE -ne 0) { throw "git commit that bai." }
            if ($Push) {
                & $git push origin HEAD
                if ($LASTEXITCODE -ne 0) { throw "git push that bai." }
                Write-Host "[OK] Da dong bo va push len GitHub thanh cong." -ForegroundColor Green
            }
        } else {
            Write-Host "[OK] Khong co thay doi moi de commit." -ForegroundColor Green
        }
    }
} finally {
    Pop-Location
}
