@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\setup-docker.ps1" %*
