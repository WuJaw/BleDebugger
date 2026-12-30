@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if errorlevel 1 goto fail

echo ============================================
echo   BleDebugger 打包 + 发布
echo ============================================

echo [1/4] 清理旧 exe...
if exist BleDebugger.exe (
    del /f /q BleDebugger.exe
    if errorlevel 1 goto exe_busy
)
if exist BleDebuggerCli.exe (
    del /f /q BleDebuggerCli.exe
    if errorlevel 1 goto cli_busy
)

echo [2/4] 单文件打包 GUI（win-x64 自包含）...
dotnet publish BleDebugger\BleDebugger.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
if errorlevel 1 goto fail
if not exist dist\BleDebugger.exe goto fail
copy /y dist\BleDebugger.exe BleDebugger.exe >nul
if errorlevel 1 goto fail

echo [3/4] 单文件打包 CLI（win-x64 自包含）...
dotnet publish BleDebuggerCli\BleDebuggerCli.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist-cli
if errorlevel 1 goto fail
if not exist dist-cli\BleDebuggerCli.exe goto fail
copy /y dist-cli\BleDebuggerCli.exe BleDebuggerCli.exe >nul
if errorlevel 1 goto fail

echo [4/4] 发布到 GitHub Release...
set "PY=C:\Users\wuergou\AppData\Local\Programs\Python\Python38\python.exe"
if not exist "%PY%" set "PY=python"
"%PY%" python\publish_release.py
if errorlevel 1 goto fail

echo.
echo 完成！BleDebugger.exe / BleDebuggerCli.exe 已发布。
goto end

:exe_busy
echo.
echo 失败：BleDebugger.exe 正在运行，请先关闭窗口再重试。
goto fail_pause

:cli_busy
echo.
echo 失败：BleDebuggerCli.exe 正在运行，请先关闭命令行窗口再重试。
goto fail_pause

:fail
echo.
echo 失败，请检查上面的错误信息。
:fail_pause
pause
exit /b 1

:end
pause
exit /b 0
