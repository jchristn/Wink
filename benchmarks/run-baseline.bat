@echo off
rem Runs the standard suite against a running bench stack (start it with start-bench-server.bat): validate, delivery, load,
rem and resilience, each with the round label given first. Any further arguments go to every command.
rem
rem   benchmarks\run-baseline.bat round1
rem   benchmarks\run-baseline.bat round2 --relay-url http://127.0.0.1:39900
rem
rem Exits with the first non-zero exit code, after running every command.
setlocal EnableDelayedExpansion

if "%~1"=="" (
  echo usage: run-baseline.bat ^<round label^> [options for every command] 1>&2
  exit /b 2
)

set "HERE=%~dp0"
set "HERE=%HERE:~0,-1%"
for %%I in ("%HERE%\..") do set "ROOT=%%~fI"
set "LABEL=%~1"
shift
set "REST="
:collect
if "%~1"=="" goto collected
set "REST=!REST! %1"
shift
goto collect
:collected

dotnet build "%ROOT%\src\Test.Relay.Benchmark\Test.Relay.Benchmark.csproj" -c Release --nologo -v quiet
if errorlevel 1 exit /b 1
set "HARNESS=%ROOT%\src\Test.Relay.Benchmark\bin\Release\net10.0\Wink.Relay.Benchmark.dll"

dotnet "%HARNESS%" validate
if errorlevel 1 exit /b 1

set RESULT=0
for %%C in (delivery load resilience) do (
  echo == %%C ^(%LABEL%^)
  dotnet "%HARNESS%" %%C --label "%LABEL%" !REST!
  set CODE=!errorlevel!
  if !CODE! equ 130 exit /b 130
  if !CODE! neq 0 if !RESULT! equ 0 set RESULT=!CODE!
)

exit /b %RESULT%
