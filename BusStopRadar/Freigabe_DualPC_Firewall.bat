@echo off
title BusStopRadar - Dual-PC Firewall Freigabe (Port 38450)
echo Fuege Windows-Firewall-Regel fuer Port 38450 (Privates Netzwerk) hinzu...
powershell -NoProfile -Command "Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile -Command \"if (-not (Get-NetFirewallRule -DisplayName ''TheBus BusStopRadar (Dual-PC 38450)'' -ErrorAction SilentlyContinue)) { New-NetFirewallRule -DisplayName ''TheBus BusStopRadar (Dual-PC 38450)'' -Direction Inbound -Protocol TCP -LocalPort 38450 -Action Allow -Profile Private,Domain | Out-Null }; Write-Host ''Fertig! Port 38450 ist jetzt im lokalen Netzwerk freigegeben.'' -ForegroundColor Green; Start-Sleep -Seconds 3\"'"
echo Fertig! Du kannst jetzt vom Streaming-PC zugreifen.
pause
