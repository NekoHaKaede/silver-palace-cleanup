[CmdletBinding()]
param(
    [switch]$RenderPreview,
    [string]$PreviewPath
)

$ErrorActionPreference = 'Stop'

$tests = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $tests
$src = Join-Path $root 'src'
$build = Join-Path $tests '.build'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path -LiteralPath $csc)) {
    throw 'C# compiler for .NET Framework 4.x was not found.'
}

if (-not $PreviewPath) {
    $PreviewPath = Join-Path $root 'docs\ui-preview.png'
}
$shaderPreviewPath = Join-Path $root 'docs\ui-shader-cache-preview.png'

# Verify before deleting a prior test build from within this repository.
$resolvedTests = (Resolve-Path -LiteralPath $tests).Path
$resolvedBuild = [System.IO.Path]::GetFullPath($build)
if (-not $resolvedBuild.StartsWith($resolvedTests + [System.IO.Path]::DirectorySeparatorChar)) {
    throw 'Unexpected test build directory.'
}
if (Test-Path -LiteralPath $build) {
    Remove-Item -LiteralPath $build -Recurse -Force
}
New-Item -ItemType Directory -Path $build | Out-Null

try {
    Write-Host 'Compiling harmless sleeper fixture...'
    & $csc /nologo /target:winexe /optimize+ /codepage:65001 `
        "/out:$build\SleepFixture.exe" "$tests\Sleeper.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Sleeper fixture compilation failed.' }

    Write-Host 'Compiling logic tests...'
    & $csc /nologo /target:exe /optimize+ /codepage:65001 /r:System.dll `
        "/out:$build\LogicTests.exe" "$tests\LogicTests.cs" "$src\GameProcessManager.cs" "$src\ShaderCacheManager.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Logic test compilation failed.' }

    & "$build\LogicTests.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Logic tests failed.' }

    if ($RenderPreview) {
        Write-Host 'Rendering UI preview...'
        & $csc /nologo /target:exe /main:RenderPreview /optimize+ /codepage:65001 `
            /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
            "/out:$build\RenderPreview.exe" "$tests\RenderPreview.cs" "$src\Program.cs" "$src\GameProcessManager.cs" `
            "$src\ShaderCacheForm.cs" "$src\ShaderCacheManager.cs"
        if ($LASTEXITCODE -ne 0) { throw 'Preview renderer compilation failed.' }

        $previewDirectory = Split-Path -Parent $PreviewPath
        if (-not (Test-Path -LiteralPath $previewDirectory)) {
            New-Item -ItemType Directory -Path $previewDirectory | Out-Null
        }

        & "$build\RenderPreview.exe" $PreviewPath $shaderPreviewPath
        if ($LASTEXITCODE -ne 0) { throw 'Preview rendering failed.' }
    }
}
finally {
    if (Test-Path -LiteralPath $build) {
        Remove-Item -LiteralPath $build -Recurse -Force
    }
}
