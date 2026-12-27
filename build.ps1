$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
. "$PSScriptRoot\build-inputs.ps1"
try {
    & $compiler @resources /nologo /target:winexe /optimize+ /codepage:65001 /warnaserror+ `
        /win32icon:"$PSScriptRoot\assets\dualmouse.ico" `
        /win32manifest:"$PSScriptRoot\DualMouse.manifest" `
        /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
        /reference:System.Runtime.Serialization.dll /reference:System.Xml.dll `
        "/out:$PSScriptRoot\DualMouse.exe" @sources
    if ($LASTEXITCODE -ne 0) { throw "DualMouse compilation failed ($LASTEXITCODE)." }
} finally {
    if ($langBundlePath -and (Test-Path -LiteralPath $langBundlePath)) {
        Remove-Item -LiteralPath $langBundlePath -Force -ErrorAction SilentlyContinue
    }
}
