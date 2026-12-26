$ErrorActionPreference = 'Stop'

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $here 'src'
$dist = Join-Path $here 'dist'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw 'C# compiler for .NET Framework 4.x was not found.'
}

if (-not (Test-Path -LiteralPath $dist)) {
    New-Item -ItemType Directory -Path $dist | Out-Null
}

$output = Join-Path $dist 'SilverPalaceCleanup.exe'
Push-Location $here
try {
    & $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 `
        "/win32manifest:$src\app.manifest" `
        /r:System.Windows.Forms.dll /r:System.Drawing.dll `
        "/out:$output" "$src\Program.cs" "$src\GameProcessManager.cs" `
        "$src\ShaderCacheForm.cs" "$src\ShaderCacheManager.cs" "$src\AssemblyInfo.cs"
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE"
    }
}
finally {
    Pop-Location
}

Get-Item -LiteralPath $output | Select-Object FullName, Length, LastWriteTime
Get-FileHash -LiteralPath $output -Algorithm SHA256 | Select-Object Hash
