@echo off
rem O GitHub nao aceita arquivos acima de 100 MB: o executavel vem em partes e e montado na primeira vez.
cd /d "%~dp0"
if not exist LabirintoDaIndisciplina.exe copy /b jogo.parte1+jogo.parte2+jogo.parte3 LabirintoDaIndisciplina.exe >nul
start "" LabirintoDaIndisciplina.exe %*
