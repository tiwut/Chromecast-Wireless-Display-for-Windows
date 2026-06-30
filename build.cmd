@echo off
setlocal enabledelayedexpansion

echo 1. Clean Project
echo 2. Build Project
set /p choice="Select an option (1-2): "

if "%choice%"=="1" (
    dotnet clean -c Release
    if exist bin rmdir /s /q bin
    if exist obj rmdir /s /q obj
    if exist dist rmdir /s /q dist
    echo Project cleaned successfully.
)

if "%choice%"=="2" (
    if not exist dist mkdir dist
    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:PublishTrimmed=false -o dist
    echo Project built successfully. Output in dist folder.
)

pause
