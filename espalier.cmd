@echo off
rem Runs Espalier from any folder:  espalier help
rem It is built on first use. After changing run\*.cs, delete the folder run\out to build it again.
if not exist "%~dp0run\out\espalier.dll" (
  dotnet build "%~dp0run" -c Release -o "%~dp0run\out" --nologo -v q || exit /b 1
)
dotnet "%~dp0run\out\espalier.dll" %*
