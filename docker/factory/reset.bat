@echo off
rem Factory reset. DESTRUCTIVE: deletes all video, clips, cameras, users, events, logs, and monitoring data, and starts again.
rem
rem Usage: reset.bat [--settings] [-y]
rem   --settings   also delete data\wink.json, so Wink starts with the default settings
rem   -y           do not ask
rem
rem The server's image deletes the files, so this reaches only the data, media, and logs folders in compose.yaml. Other files
rem in those folders are kept.
setlocal
set "SETTINGS="
set "ASK=1"
:arguments
if "%~1"=="" goto confirm
if /i "%~1"=="--settings" (
  set "SETTINGS=--settings"
  shift
  goto arguments
)
if /i "%~1"=="-y" (
  set "ASK="
  shift
  goto arguments
)
echo Usage: %~nx0 [--settings] [-y]
exit /b 1

:confirm
cd /d "%~dp0.."
if not defined ASK goto reset
echo This deletes ALL video, clips, cameras, users, events, and logs. It cannot be undone.
if defined SETTINGS (echo Your settings in data\wink.json are deleted too.) else (echo Your settings in data\wink.json are kept.)
set "ANSWER="
set /p "ANSWER=Type RESET to continue: "
if not "%ANSWER%"=="RESET" (
  echo Cancelled.
  exit /b 1
)

:reset
docker compose --profile telemetry down --volumes --remove-orphans
if errorlevel 1 exit /b %errorlevel%
docker compose run --rm --no-deps -T wink-server factory-reset %SETTINGS%
if errorlevel 1 exit /b %errorlevel%
docker compose up -d
if errorlevel 1 exit /b %errorlevel%
echo Reset complete. Open http://127.0.0.1:8801 and sign in as admin@wink with the password: password
echo If .env sets WINK_ADMIN_EMAIL or WINK_ADMIN_PASSWORD, use those.
endlocal
