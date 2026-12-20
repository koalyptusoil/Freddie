@echo off
setlocal
pushd "%~dp0" || exit /b 1
echo Testing Freddie at 48 kHz, 128 frames. This does not open your audio device.
echo.
".\Freddie.exe" --benchmark 128 2>&1 | more
echo.
echo See WINDOWS.txt for audio settings and how to read the results.
popd
pause
