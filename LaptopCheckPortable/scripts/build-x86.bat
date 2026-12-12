@echo off
setlocal
cd /d "%~dp0..\src"
dotnet publish LaptopCheckPortable.csproj -c Release -r win-x86 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0..\dist\win-x86"
if errorlevel 1 pause
