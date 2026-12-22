#!/usr/bin/env bash
# Gera saida/Instalar-Hub.exe. Precisa do .NET SDK 10 e do NSIS (makensis).
set -euo pipefail
cd "$(dirname "$0")"
versao=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Hub.csproj)
rm -rf saida
dotnet publish src -c Release -r win-x64 --self-contained -o saida/win-x64 \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
makensis -V2 -INPUTCHARSET UTF8 -DVERSAO="$versao" instalador/hub.nsi
ls -lh saida/*.exe
