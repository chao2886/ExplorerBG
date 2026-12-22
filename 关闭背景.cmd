@echo off
taskkill /f /im ExplorerBG.exe >nul 2>nul
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\ExplorerBG.lnk" >nul 2>nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v ExplorerBG /f >nul 2>nul
