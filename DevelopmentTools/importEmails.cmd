@ECHO OFF
SETLOCAL

CD %~dp0..
IF ERRORLEVEL 1 EXIT /B 1

ECHO Exporting Emails...
%USERPROFILE%\Data\win-x64\Det.exe export-eml %USERPROFILE%\Data\ProgramData\Outlook\Employment.pst Employment\Employment %USERPROFILE%\Data\Inbox\JobEmails

.\DevelopmentTools\jobsdb.exe import %USERPROFILE%\Data\Inbox\JobEmails

ECHO Email Importing Complete
