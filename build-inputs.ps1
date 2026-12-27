$sources = @(Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Recurse -File -Filter '*.cs' | Sort-Object FullName | Select-Object -ExpandProperty FullName)
$langSource = [System.IO.File]::ReadAllText("$PSScriptRoot\src\Services\Lang.cs", [System.Text.Encoding]::UTF8)
$catalogMatch = [regex]::Match($langSource, 'string\[\]\s+Codes\s*=\s*\{([^}]+)\}', [System.Text.RegularExpressions.RegexOptions]::Singleline)
if (-not $catalogMatch.Success) { throw "Could not find Lang.Codes catalog in src/Services/Lang.cs." }
$codes = @([regex]::Matches($catalogMatch.Groups[1].Value, '"([a-z]{2,3}-[A-Z]{2})"') | ForEach-Object { $_.Groups[1].Value })
if ($codes.Count -eq 0) { throw "No locale codes matched in Lang.Codes." }

$langBundlePath = Join-Path ([System.IO.Path]::GetTempPath()) ("DualMouse.langs." + [Guid]::NewGuid().ToString('N') + '.bin')
$rawStream = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter($rawStream, [System.Text.Encoding]::UTF8)
try {
    foreach ($code in $codes) {
        $langFile = "$PSScriptRoot\languages\$code.json"
        if (-not (Test-Path -LiteralPath $langFile)) { throw "Missing language file: $langFile" }
        $jsonBytes = [System.IO.File]::ReadAllBytes($langFile)
        $writer.Write($code)
        $writer.Write($jsonBytes.Length)
        $writer.Write($jsonBytes)
    }
    $writer.Flush()
    $rawBytes = $rawStream.ToArray()
} finally {
    $writer.Dispose()
    $rawStream.Dispose()
}

$fileStream = [System.IO.File]::Create($langBundlePath)
try {
    $deflate = New-Object System.IO.Compression.DeflateStream($fileStream, [System.IO.Compression.CompressionLevel]::Optimal)
    try {
        $deflate.Write($rawBytes, 0, $rawBytes.Length)
    } finally {
        $deflate.Dispose()
    }
} finally {
    $fileStream.Dispose()
}

$resources = @("/resource:$langBundlePath,langs.bin")
