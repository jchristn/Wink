@echo off
rem Builds the relay image from this working tree, under the tag that docker/relay/compose.yaml ships, and starts the
rem isolated bench stack (benchmarks/docker/compose.yaml): the relay and the deterministic Expo stub on 127.0.0.1:399xx.
rem
rem   benchmarks\start-bench-server.bat
rem   set WINK_RELAY_BENCH_IMAGE=my/relay:test && benchmarks\start-bench-server.bat     build and run under another tag
rem
rem Stop with: docker compose -f benchmarks\docker\compose.yaml down -v
setlocal

set "HERE=%~dp0"
set "HERE=%HERE:~0,-1%"
for %%I in ("%HERE%\..") do set "ROOT=%%~fI"
if "%WINK_RELAY_BENCH_IMAGE%"=="" set "WINK_RELAY_BENCH_IMAGE=jchristn77/wink-relay:v0.3.0"

echo Building %WINK_RELAY_BENCH_IMAGE% from %ROOT%
docker build -f "%ROOT%\src\Wink.Relay.Server\Dockerfile" -t "%WINK_RELAY_BENCH_IMAGE%" "%ROOT%"
if errorlevel 1 exit /b 1

echo Starting the bench stack
docker compose -f "%HERE%\docker\compose.yaml" up -d --build --wait --wait-timeout 300
if errorlevel 1 exit /b 1
docker compose -f "%HERE%\docker\compose.yaml" ps
exit /b 0
