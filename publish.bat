@echo off
chcp 65001 >nul
echo Touchpad Tablet yayinlaniyor, biraz surebilir...
dotnet publish -c Release -o publish
if errorlevel 1 (
    echo.
    echo HATA: yayinlama basarisiz oldu. Yukaridaki mesaji kontrol et.
    pause
    exit /b 1
)
powershell -NoProfile -Command "Compress-Archive -Path 'publish\TouchpadTablet.exe','README.md' -DestinationPath 'TouchpadTablet-v1.1.zip' -Force"
echo.
echo Hazir:
echo   publish\TouchpadTablet.exe
echo   TouchpadTablet-v1.1.zip  (arkadaslarina bunu gonder)
pause
