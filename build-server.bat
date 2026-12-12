@echo off
rem Build and push the Wink server image for amd64 and arm64. Usage: build-server.bat v0.1.0
if "%~1"=="" (
  echo Usage: %~nx0 TAG
  exit /b 1
)
cd /d "%~dp0"
docker buildx build --platform linux/amd64,linux/arm64/v8 --tag jchristn77/wink-server:%~1 --tag jchristn77/wink-server:latest --push -f src/Wink.Server/Dockerfile .
