param([Parameter(Mandatory=$true)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$references = @('WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\WindowsBase.dll',
    'WPF\System.Speech.dll', 'System.Xaml.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll') | ForEach-Object {
    '/reference:' + (Join-Path $net $_)
}
$art = Join-Path (Split-Path $PSScriptRoot) '角色素材'
$sprites = [ordered]@{
    '桐人-待机.png'='kirito.png'; '桐人-动作.png'='kirito.actions.png'
}
foreach($key in @('k-alo','k-academy','k-ggo','a-sao','a-alo','a-stacia','a-casual')) {
    $sprites["换装\$key.png"]="$key.png"
    $sprites["换装\$key-actions.png"]="$key.actions.png"
}
$resources = foreach ($name in $sprites.Keys) { '/resource:' + (Join-Path $art $name) + ',' + $sprites[$name] }
$sources = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& (Join-Path $net 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ("/out:" + $OutputPath) ("/win32icon:" + (Join-Path $art '桌宠图标.ico')) $references $resources $sources
exit $LASTEXITCODE
