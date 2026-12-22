@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\k8s-open.ps1" %*
