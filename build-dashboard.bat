@echo off
rem Build and push the Wink dashboard image for amd64 and arm64. Usage: build-dashboard.bat v0.1.0
if "%~1"=="" (
  echo Usage: %~nx0 TAG
  exit /b 1
)
cd /d "%~dp0"
docker buildx build --platform linux/amd64,linux/arm64/v8 --tag jchristn77/wink-dashboard:%~1 --tag jchristn77/wink-dashboard:latest --push dashboard
