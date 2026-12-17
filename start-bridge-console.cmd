@echo off
title DPDFNet microphone bridge
echo This runs the microphone bridge. Close this window to stop it.
echo Select CABLE Output as the microphone in your application.
echo Do not start more than one bridge instance.
"C:\c\Users\Soopy\DPDFNet-env\Scripts\python.exe" -u "%~dp0bridge.py" --config "%~dp0settings.json"
echo Bridge stopped. If there was an error, read it above.
pause
