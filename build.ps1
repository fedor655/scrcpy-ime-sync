param(
    [string]$OutDir = $PSScriptRoot
)

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$src = Join-Path $PSScriptRoot "scrcpy-ime-sync.cs"
$out = Join-Path $OutDir "scrcpy-ime-sync.exe"

& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$out" "$src"
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Built $out"
