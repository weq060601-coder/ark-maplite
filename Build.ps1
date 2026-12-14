$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw 'Missing Windows .NET Framework 4.x'}
[IO.Directory]::CreateDirectory("$PSScriptRoot\dist")|Out-Null
$assets='scalar.wasm','index5','index6','head5','head6','chunks.txt','empty.pak'
$res=$assets|ForEach-Object {"/resource:assets\$_,$_"}
& $csc /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /win32manifest:app.manifest /out:dist\MapLite.exe $res Window.cs SteamLocator.cs Setup.cs Cook.cs Index.cs Dlc.cs
if($LASTEXITCODE){throw "Build failed"}
if(Test-Path -LiteralPath Verify.cs){
    & $csc /nologo /codepage:65001 /platform:x64 /optimize+ /target:exe /main:Verify /out:Verify.exe $res Verify.cs Window.cs SteamLocator.cs Setup.cs Cook.cs Index.cs Dlc.cs
    if($LASTEXITCODE){throw "Test build failed"}
}
