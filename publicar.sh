#!/bin/sh
# Gera publicado/Desinstalador.exe
cd "$(dirname "$0")" && dotnet publish src/App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publicado
