@echo off
rem Factory reset. DESTRUCTIVE: deletes every recording, event, camera, user, setting, log, and metric.
rem Usage: reset.bat [-y]    (-y skips the question)
setlocal
set "COMPOSE=%~dp0..\compose.yaml"
if /i "%~1"=="-y" goto reset
echo This deletes ALL recordings, cameras, users, settings, and logs. It cannot be undone.
set "ANSWER="
set /p ANSWER=Continue? (y/N): 
if /i not "%ANSWER%"=="y" (
  echo Cancelled.
  exit /b 0
)
:reset
docker compose -f "%COMPOSE%" down --volumes --remove-orphans
if errorlevel 1 exit /b %errorlevel%
docker compose -f "%COMPOSE%" up -d
if errorlevel 1 exit /b %errorlevel%
echo Reset complete. Dashboard: http://127.0.0.1:8801
echo New administrator password: docker compose -f "%COMPOSE%" exec wink-server cat data/initial-admin.txt
endlocal
