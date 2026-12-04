param(
    [string]$IssPath = "installer\\CbrEditor.iss",
    [string]$ISCCPath = ""
)

function Find-ISCC {
    $cmd = Get-Command ISCC -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $cands = @(
        "$Env:ProgramFiles(x86)\\Inno Setup 6\\ISCC.exe",
        "$Env:ProgramFiles\\Inno Setup 6\\ISCC.exe"
    )
    foreach ($c in $cands) {
        if (Test-Path $c) { return $c }
    }
    return $null
}

Write-Host "Build installer wrapper: checking for ISCC..."
if ($ISCCPath -ne "") {
    if (Test-Path $ISCCPath) {
        $iscc = $ISCCPath
        Write-Host "Using ISCC from parameter: $iscc"
    } else {
        Write-Error "Provided ISCCPath not found: $ISCCPath"
        exit 3
    }
} else {
    $iscc = Find-ISCC
    if (-not $iscc) {
        Write-Host "ISCC.exe not found. Please install Inno Setup and ensure ISCC is on PATH." -ForegroundColor Yellow
        Write-Host "Download: https://jrsoftware.org/isinfo.php"
        Write-Host "After installing, run: ISCC.exe $IssPath";
        exit 2
    }
    Write-Host "Using ISCC: $iscc"
}
Write-Host "Compiling: $IssPath"
& "$iscc" $IssPath
if ($LASTEXITCODE -ne 0) {
    Write-Error "ISCC failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

Write-Host "Installer compiled successfully." -ForegroundColor Green
