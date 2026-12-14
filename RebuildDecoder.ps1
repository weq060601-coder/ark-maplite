# Optional developer step. Zig 0.13.0. The standard build uses the supplied module.
param([string]$Zig='zig')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$zip=Join-Path $PSScriptRoot 'vendor\ooz-source.zip'
if((Get-FileHash -LiteralPath $zip).Hash -ne 'EE0B2ED559F0F9682332765A7AB220A438C82EDFEA26F36E1B412E2F748B3703'){throw 'Unexpected source archive'}
$build=Join-Path $PSScriptRoot '.build'
Expand-Archive -LiteralPath $zip -DestinationPath $build -Force
$l=Join-Path $build 'SnosMe-ooz-wasm-ebed828\lib'
$env:ZIG_GLOBAL_CACHE_DIR=Join-Path $build 'cache'
$env:ZIG_LOCAL_CACHE_DIR=Join-Path $build 'local'
& $Zig c++ -target wasm32-freestanding -O3 -ffreestanding -fno-builtin -fno-exceptions -fno-rtti -nostdlib -fno-stack-protector -Iscalar "-I$l" "$l\kraken.cpp" "$l\bitknit.cpp" "$l\lzna.cpp" scalar\runtime.cpp "-Wl,--strip-all" "-Wl,--no-entry" "-Wl,--export=input" "-Wl,--export=output" "-Wl,--export=decode" "-Wl,--export-memory" "-Wl,-z,stack-size=1048576" -o assets\scalar.wasm
if($LASTEXITCODE){throw 'Decoder build failed'}
