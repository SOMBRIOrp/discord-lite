@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
 echo Instale o SDK .NET 8: https://dotnet.microsoft.com/download/dotnet/8.0
 pause
 exit /b 1
)
dotnet publish DiscordLite.csproj -c Release -r win-x64 --self-contained false -o Publicado
if errorlevel 1 (echo Falha na compilacao & pause & exit /b 1)
echo Executavel em Publicado\DiscordLite.exe
pause
