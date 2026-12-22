@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\setup-k8s.ps1" %*
