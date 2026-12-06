@echo off
REM Double-click: PostgreSQL + migrations + database update + api (Development, Swagger at http://127.0.0.1:5080/swagger).
cd /d "%~dp0.."
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0docker-app.ps1"
echo.
echo docker-app finished with exit code %ERRORLEVEL%. Logs: .kmg\temp\
pause
