$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$testExe = Join-Path $env:TEMP ("DualMouseTests." + [Guid]::NewGuid().ToString('N') + '.exe')
. "$PSScriptRoot\build-inputs.ps1"
try {
    & $compiler @resources /nologo /target:exe /main:DualMouseTests /codepage:65001 /warnaserror+ `
        /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
        /reference:System.Runtime.Serialization.dll /reference:System.Xml.dll `
        "/out:$testExe" @sources "$PSScriptRoot\tests\DualMouseTests.cs"
    if ($LASTEXITCODE -ne 0) { throw "DualMouseTests compilation failed ($LASTEXITCODE)." }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "DualMouseTests failed ($LASTEXITCODE)." }
} finally {
    if ($langBundlePath -and (Test-Path -LiteralPath $langBundlePath)) {
        Remove-Item -LiteralPath $langBundlePath -Force -ErrorAction SilentlyContinue
    }
    if ($testExe -and (Test-Path -LiteralPath $testExe)) {
        Remove-Item -LiteralPath $testExe -Force -ErrorAction SilentlyContinue
    }
}
