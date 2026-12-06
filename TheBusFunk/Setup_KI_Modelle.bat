@echo off
chcp 65001 >nul
echo =====================================================================
echo   TheBusFunk v2.0 - Offline KI-Modelle Setup (Piper + Whisper + Gemma)
echo =====================================================================
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup_KI_Modelle.ps1"
echo.
pause
