# Roda os testes e gera dist\CasualNoMore.exe
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet test --nologo
if ($LASTEXITCODE) { throw 'Os testes falharam; nada foi publicado.' }
dotnet publish src/CasualNoMore -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist --nologo
if ($LASTEXITCODE) { throw 'Falha ao publicar. Se o CasualNoMore estiver aberto, feche-o e tente de novo.' }
Write-Host 'Pronto: dist\CasualNoMore.exe'
