@echo off
rem Compila o codigo C# e abre o jogo.
cd /d "%~dp0"
set "PATH=%PATH%;%ProgramFiles%\dotnet"
dotnet build game\Labirinto.sln --nologo -v quiet || (pause & exit /b 1)
call "%~dp0godot.cmd" --headless --path game --import >nul 2>&1
call "%~dp0godot.cmd" --path game %* || pause
