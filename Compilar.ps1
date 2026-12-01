$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$refs = 'Devices', 'Foundation', 'Storage' | ForEach-Object {
    '/reference:' + (Join-Path $metadata "Windows.$_.winmd")
}
foreach ($assembly in 'System.Runtime', 'System.Runtime.InteropServices.WindowsRuntime') {
    $assemblyDir = Join-Path $env:WINDIR "Microsoft.NET\assembly\GAC_MSIL\$assembly"
    $dll = Get-ChildItem -LiteralPath $assemblyDir -Recurse -Filter "$assembly.dll" | Select-Object -First 1
    $refs += '/reference:' + $dll.FullName
}
$sources = @(
    'Program.cs',
    'InterfaceText.cs',
    'Session.cs',
    'OverlayServer.cs',
    'MainForm.cs',
    'HeartRateCapture.cs',
    'DemoHeartRateSource.cs',
    'SelfTestRunner.cs',
    'GarminReader.cs',
    'Sqlite.cs',
    'HistoryStore.cs',
    'HistoryForm.cs'
) | ForEach-Object { Join-Path $root "src\$_" }
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /optimize+ /platform:x64 @refs /reference:System.Web.Extensions.dll "/resource:$root\src\overlay.html,overlay.html" "/out:$root\GarminOBS.exe" $sources
exit $LASTEXITCODE


