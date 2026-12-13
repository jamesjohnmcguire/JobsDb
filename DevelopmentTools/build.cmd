@ECHO OFF
SETLOCAL

PUSHD "%~dp0..\SourceCode"
IF ERRORLEVEL 1 EXIT /B 1

ECHO.
ECHO Updating database...
CALL "%~dp0updateDatabase.cmd" %*
IF NOT "%ERRORLEVEL%"=="0" GOTO error

ECHO.
ECHO Rebuilding solution...
dotnet build --configuration Release -restore --target:Rebuild
IF NOT "%ERRORLEVEL%"=="0" GOTO error

:test
ECHO.
ECHO Running Automated Tests...
CALL "%~dp0test.cmd"
IF NOT "%ERRORLEVEL%"=="0" GOTO error

POPD
EXIT /B 0

IF /I "%~1"=="release" GOTO release
GOTO :EOF

:release
ECHO.
ECHO Building Release JobsDb.CommandLine...
dotnet publish --configuration Release --output JobsDb.CommandLine/Release/win-x64 -p:DebugType=embedded;IncludeNativeLibrariesForSelfExtract=true;PublishReadyToRun=true;PublishSingleFile=true -restore --runtime win-x64 --self-contained -target:Rebuild JobsDb.CommandLine/JobsDb.CommandLine.csproj
IF NOT "%ERRORLEVEL%"=="0" GOTO error

MOVE /Y "JobsDb.CommandLine\Release\win-x64\jobsdb.exe" "%~dp0jobsdb.exe"
IF NOT "%ERRORLEVEL%"=="0" GOTO error

:error
SET "resultCode=%ERRORLEVEL%"
ECHO Build workflow failed with exit code %resultCode%.
POPD
EXIT /B %resultCode%
