@echo off
chcp 65001 >nul
echo Touchpad Tablet yayinlaniyor, biraz surebilir...
dotnet publish -c Release -o publish
if errorlevel 1 (
    echo.
    echo HATA: yayinlama basarisiz oldu.
    pause
    exit /b 1
)
powershell -NoProfile -Command "Compress-Archive -Path 'publish\TouchpadTablet.exe','README.md' -DestinationPath 'TouchpadTablet-v1.0.2.zip' -Force"
echo.
echo Hazir:
echo   publish\TouchpadTablet.exe
echo   TouchpadTablet-v1.0.2.zip
pause
