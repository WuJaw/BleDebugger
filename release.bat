@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if errorlevel 1 goto fail

echo ============================================
echo   BleDebugger 打包 + 发布
echo ============================================

echo [1/4] 创建本次打包目录...
set "RELEASE_DIR=%TEMP%\BleDebugger-release-%RANDOM%-%RANDOM%-%RANDOM%"
mkdir "%RELEASE_DIR%"
if errorlevel 1 goto fail
echo "%RELEASE_DIR%"

echo [2/4] 单文件打包 GUI（win-x64，依赖 .NET 8 Desktop Runtime）...
dotnet publish src\BleDebugger\BleDebugger.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:PublishTrimmed=false -o "%RELEASE_DIR%"
if errorlevel 1 goto fail
if not exist "%RELEASE_DIR%\BleDebugger.exe" goto fail

echo [3/4] 单文件打包 CLI（win-x64，依赖 .NET 8 Runtime）...
dotnet publish src\BleDebuggerCli\BleDebuggerCli.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:PublishTrimmed=false -o "%RELEASE_DIR%"
if errorlevel 1 goto fail
if not exist "%RELEASE_DIR%\BleDebuggerCli.exe" goto fail
copy /y "%RELEASE_DIR%\BleDebugger.exe" "%CD%\BleDebugger.exe" >nul 2>&1
if errorlevel 1 goto copy_failed
copy /y "%RELEASE_DIR%\BleDebuggerCli.exe" "%CD%\BleDebuggerCli.exe" >nul 2>&1
if errorlevel 1 goto copy_failed
if /i "%~1"=="--build-only" (
    echo 打包完成，EXE 位于 "%CD%"。
    exit /b 0
)

echo [4/4] 发布到 GitHub Release...
set "PY=C:\Users\wuergou\AppData\Local\Programs\Python\Python38\python.exe"
if not exist "%PY%" set "PY=python"
"%PY%" tools\publish_release.py "%RELEASE_DIR%\BleDebugger.exe"
if errorlevel 1 goto fail

echo.
echo 完成！BleDebugger.exe / BleDebuggerCli.exe 已发布。
goto end

:copy_failed
echo 无法覆盖根目录 EXE。请关闭正在运行的 BleDebugger 后再打包。
echo 本次构建的文件位于 "%RELEASE_DIR%"。

:fail
echo.
echo 失败，请检查上面的错误信息。
if /i "%~1"=="--build-only" exit /b 1
pause
exit /b 1

:end
pause
exit /b 0
