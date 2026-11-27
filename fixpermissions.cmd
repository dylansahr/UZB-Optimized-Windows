@echo off

takeown /F . /R /D Y
icacls "." /reset /T
