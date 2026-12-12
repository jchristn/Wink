@echo off
rem Pull the latest images and recreate the stack. Recordings, the database, and settings are kept.
setlocal
cd /d "%~dp0"
docker compose pull
if errorlevel 1 exit /b %errorlevel%
docker compose down
if errorlevel 1 exit /b %errorlevel%
docker compose up -d
if errorlevel 1 exit /b %errorlevel%
docker ps -a
endlocal
