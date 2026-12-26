# Programı derler ve cikti\MiniYaziciKurulum.exe dosyasını üretir.
$ErrorActionPreference = 'Stop'
$kok = Split-Path $PSScriptRoot -Parent
$hedef = Join-Path $kok 'cikti\program'
if (Test-Path $hedef) { Remove-Item $hedef -Recurse -Force }
dotnet publish (Join-Path $kok 'src\MiniYazici\MiniYazici.csproj') -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:DebugType=none -o $hedef --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız.' }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 bulunamadı: winget install JRSoftware.InnoSetup' }
& $iscc /Q (Join-Path $PSScriptRoot 'MiniYazici.iss')
if ($LASTEXITCODE -ne 0) { throw 'Kurulum dosyası üretilemedi.' }
Get-Item (Join-Path $kok 'cikti\MiniYaziciKurulum.exe') | Select-Object FullName, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
