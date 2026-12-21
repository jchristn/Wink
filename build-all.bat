@echo off
setlocal

if "%~1"=="" (
    echo Usage: build-all.bat ^<tag^>
    echo Example: build-all.bat v0.3.0
    endlocal
    exit /b 1
)

set "TAG=%~1"

pushd "%~dp0"

echo === Building Wink server image ===
call "%~dp0build-server.bat" "%TAG%"
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :done

echo === Building Wink relay image ===
call "%~dp0build-relay.bat" "%TAG%"
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :done

echo === Building Wink dashboard image ===
call "%~dp0build-dashboard.bat" "%TAG%"
set "EXIT_CODE=%ERRORLEVEL%"

:done
if "%EXIT_CODE%"=="0" echo === All images built for %TAG% and latest, pushed to Docker Hub, and pulled locally ===
popd
endlocal & exit /b %EXIT_CODE%
