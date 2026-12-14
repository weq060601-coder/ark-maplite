$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
& .\Build.ps1
$utf8=[Text.UTF8Encoding]::new($true)
foreach($item in @{'一键安装'='install';'一键卸载'='remove'}.GetEnumerator()){
    $cmd=@('@echo off','setlocal','if not exist "%~dp0MapLite.exe" (','  echo Please extract the entire ZIP first.','  pause','  exit /b 1',')',('start "" "%~dp0MapLite.exe" /'+$item.Value),'') -join [Environment]::NewLine
    [IO.File]::WriteAllText("$PSScriptRoot\dist\$($item.Key).cmd",$cmd,[Text.Encoding]::ASCII)
}
[IO.File]::WriteAllText("$PSScriptRoot\dist\使用说明.txt",[IO.File]::ReadAllText("$PSScriptRoot\使用说明.txt").Replace(([string][char]13),'').Replace(([string][char]10),[Environment]::NewLine),$utf8)
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Write-MapLiteZip ([string]$File,[string]$Base,[string[]]$Names) {
    $out=Join-Path $PSScriptRoot $File
    if(Test-Path -LiteralPath $out){Remove-Item -LiteralPath $out}
    $zip=[IO.Compression.ZipFile]::Open($out,'Create',[Text.Encoding]::UTF8)
    try{
        foreach($n in $Names) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $Base $n),$n,[IO.Compression.CompressionLevel]::Optimal)|Out-Null
        }
    }finally{$zip.Dispose()}
}
$source=@('Build.ps1','RebuildDecoder.ps1','Package.ps1','Cook.cs','Dlc.cs','Index.cs','Setup.cs','Window.cs','SteamLocator.cs','Verify.cs','app.manifest','README.md','使用说明.txt',
 'assets/scalar.wasm','assets/index5','assets/index6','assets/head5','assets/head6','assets/chunks.txt','assets/empty.pak',
 'scalar/cassert','scalar/emmintrin.h','scalar/runtime.cpp','scalar/stdlib.h','scalar/string.h',
 'vendor/GPL-3.0.txt','vendor/retoc-LICENSE.txt','vendor/ooz-source.zip')
Write-MapLiteZip 'dist\Source.zip' $PSScriptRoot $source
Write-MapLiteZip 'MapLite-v1.1.0-Windows-x64.zip' "$PSScriptRoot\dist" @('一键安装.cmd','一键卸载.cmd','MapLite.exe','使用说明.txt','Source.zip')
Get-FileHash -LiteralPath 'MapLite-v1.1.0-Windows-x64.zip'|ForEach-Object Hash
