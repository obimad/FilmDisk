@echo off
cd /d "%~dp0"
if exist "%~dp0artifacts\releases\FilmDisk-0.3.8\Brennsuite.exe" (
  start "" "%~dp0artifacts\releases\FilmDisk-0.3.8\Brennsuite.exe" --no-burner-probe
) else if exist "%~dp0src\Brennsuite.App\bin\Release\net8.0-windows\Brennsuite.exe" (
  start "" "%~dp0src\Brennsuite.App\bin\Release\net8.0-windows\Brennsuite.exe" --no-burner-probe
) else (
  echo FilmDisk zuerst mit dotnet build src/Brennsuite.App -c Release bauen. Siehe README.md.
  exit /b 1
)
