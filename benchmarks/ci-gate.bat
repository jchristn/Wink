@echo off
rem The CI gate: runs the deterministic delivery-correctness suite against a running bench stack and compares it with the
rem committed baseline. Exits with compare's code (0 no regression, 1 regression), or with the harness's code when the run
rem itself could not finish (2 bad usage, 3 incomplete, 130 cancelled).
rem
rem   benchmarks\start-bench-server.bat && benchmarks\ci-gate.bat
rem   benchmarks\ci-gate.bat --update      write a new baseline (a reviewed change: say why in the commit message)
setlocal

set "HERE=%~dp0"
set "HERE=%HERE:~0,-1%"
for %%I in ("%HERE%\..") do set "ROOT=%%~fI"
set "RESULTS=%HERE%\results"
set "BASELINE=%HERE%\baselines\delivery-relay-synthetic.json"

set UPDATE=0
if "%~1"=="--update" (
  set UPDATE=1
) else if not "%~1"=="" (
  echo usage: ci-gate.bat [--update] 1>&2
  exit /b 2
)
if not "%~2"=="" (
  echo usage: ci-gate.bat [--update] 1>&2
  exit /b 2
)

if not exist "%RESULTS%" mkdir "%RESULTS%"
del /q "%RESULTS%\*-delivery-relay-synthetic-gate.json" "%RESULTS%\*-delivery-relay-synthetic-gate.md" 2>nul
del /q "%RESULTS%\*-compare-gate.json" "%RESULTS%\*-compare-gate.md" 2>nul

dotnet build "%ROOT%\src\Test.Relay.Benchmark\Test.Relay.Benchmark.csproj" -c Release --nologo -v quiet
if errorlevel 1 exit /b 1
set "HARNESS=%ROOT%\src\Test.Relay.Benchmark\bin\Release\net10.0\Wink.Relay.Benchmark.dll"

dotnet "%HARNESS%" validate
if errorlevel 1 exit /b 1

dotnet "%HARNESS%" delivery --label gate --redact-machine
set CODE=%errorlevel%
if not "%CODE%"=="0" if not "%CODE%"=="1" exit /b %CODE%

set "CANDIDATE="
for %%F in ("%RESULTS%\*-delivery-relay-synthetic-gate.json") do set "CANDIDATE=%%~fF"
if "%CANDIDATE%"=="" (
  echo ci-gate: the delivery run wrote no report 1>&2
  exit /b 1
)

if "%UPDATE%"=="1" (
  if not "%CODE%"=="0" (
    echo ci-gate: not updating the baseline, because some probes failed 1>&2
    exit /b 1
  )
  if not exist "%HERE%\baselines" mkdir "%HERE%\baselines"
  copy /y "%CANDIDATE%" "%BASELINE%" >nul
  copy /y "%CANDIDATE:.json=.md%" "%HERE%\baselines\delivery-relay-synthetic.md" >nul
  echo ci-gate: baseline updated: %BASELINE%
  exit /b 0
)

dotnet "%HARNESS%" compare --baseline "%BASELINE%" --candidate "%CANDIDATE%" --name gate
exit /b %errorlevel%
