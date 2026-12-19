@echo off
rem ---------------------------------------------------------------------------
rem  Firma digital de SPECS OPTIMUS (programa, instalador y desinstalador).
rem  Requiere: un certificado de firma de código (.pfx) y signtool.exe
rem  (viene con el Windows SDK). Configurá estas dos variables antes de usarlo:
rem     set SPECS_PFX=C:\ruta\a\tu-certificado.pfx
rem     set SPECS_PFX_PASS=contraseña-del-certificado
rem  Uso:
rem     firmar.cmd ..\publish\SPECS.exe        (firma el programa antes de empaquetarlo)
rem     makensis -DSIGNCMD="firmar.cmd" SPECS.nsi   (firma el instalador y el desinstalador)
rem ---------------------------------------------------------------------------
if "%SPECS_PFX%"=="" (
  echo Falta la variable SPECS_PFX con la ruta del certificado .pfx
  exit /b 1
)
signtool sign /fd SHA256 /f "%SPECS_PFX%" /p "%SPECS_PFX_PASS%" /tr http://timestamp.digicert.com /td SHA256 /d "SPECS OPTIMUS" %1
exit /b %ERRORLEVEL%
