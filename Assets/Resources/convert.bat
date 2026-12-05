
@echo off
title MP3 to WAV Converter

echo ============================
echo       MP3 TO WAV
echo ============================
echo.

for /r %%f in (*.mp3) do (
    echo Convirtiendo: %%f

    ffmpeg -y -i "%%f" -ar 44100 -ac 2 -sample_fmt s16 "%%~dpnf.wav"
)

echo.
echo Conversion finalizada.
pause
