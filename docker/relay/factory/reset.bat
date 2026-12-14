@echo off
rem Factory reset of the relay. DESTRUCTIVE: deletes every registered server, device, push record, audit record, log, and the
rem monitoring data, and starts again. Every Wink server must register again, and every phone must register again with it.
rem
rem Usage: reset.bat [--settings] [-y]
rem   --settings   also delete data\relay.json, so the relay starts with the default settings
rem   -y           do not ask
rem
rem The relay's image deletes the files, so this reaches only the data and logs folders in compose.yaml. Other files in those
rem folders, .env, and Caddy's certificates are kept.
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
echo This deletes ALL registered servers, devices, push records, audit records, and logs. It cannot be undone.
if defined SETTINGS (echo Your settings in data\relay.json are deleted too.) else (echo Your settings in data\relay.json are kept.)
set "ANSWER="
set /p "ANSWER=Type RESET to continue: "
if not "%ANSWER%"=="RESET" (
  echo Cancelled.
  exit /b 1
)

:reset
docker compose --profile telemetry down --remove-orphans
if errorlevel 1 exit /b %errorlevel%
docker volume rm -f wink-relay_prometheus wink-relay_tempo wink-relay_grafana >nul
docker compose run --rm --no-deps -T wink-relay factory-reset %SETTINGS%
if errorlevel 1 exit /b %errorlevel%
docker compose up -d
if errorlevel 1 exit /b %errorlevel%
echo Reset complete. Check that https://RELAY_DOMAIN/v1.0/api/health answers.
endlocal
