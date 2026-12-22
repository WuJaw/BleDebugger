@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ============================================
echo   BleDebugger 打包 + 发布
echo ============================================

echo [1/3] 清理旧 exe...
if exist BleDebugger.exe del /f /q BleDebugger.exe

echo [2/3] 单文件打包（win-x64 自包含）...
dotnet publish BleDebugger\BleDebugger.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
if errorlevel 1 goto fail
copy /y dist\BleDebugger.exe BleDebugger.exe >nul
if errorlevel 1 goto fail

echo [3/3] 发布到 GitHub Release...
"C:\Users\wuergou\AppData\Local\Programs\Python\Python38\python.exe" python\publish_release.py
if errorlevel 1 goto fail

echo.
echo 完成！BleDebugger.exe 已发布。
goto end

:fail
echo.
echo 失败，请检查上面的错误信息。
exit /b 1

:end
pause
