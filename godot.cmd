@echo off
rem Localiza o Godot .NET (versao console) e repassa os argumentos.
rem Para usar outra instalacao, defina a variavel de ambiente GODOT com o caminho do executavel.
if not defined GODOT for /d %%p in ("%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*") do (
  for /d %%d in ("%%p\Godot_*") do for %%e in ("%%d\*_console.exe") do set "GODOT=%%e"
)
if not defined GODOT (echo Godot .NET nao encontrado. Instale-o ou defina a variavel GODOT. & exit /b 1)
"%GODOT%" %*
