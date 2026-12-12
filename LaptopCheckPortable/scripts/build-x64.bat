@echo off
setlocal
cd /d "%~dp0..\src"
dotnet publish LaptopCheckPortable.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0..\dist\win-x64"
if errorlevel 1 pause
