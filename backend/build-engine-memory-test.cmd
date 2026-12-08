@echo off
setlocal
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "FILMDISK_VS=%%i"
if not defined FILMDISK_VS exit /b 1
call "%FILMDISK_VS%\VC\Auxiliary\Build\vcvars64.bat"
if errorlevel 1 exit /b 1
if not exist "%~dp0..\artifacts\native-build" mkdir "%~dp0..\artifacts\native-build"
pushd "%~dp0..\artifacts\native-build"
cl /nologo /EHsc /std:c++17 /O2 /MT /D_CRT_SECURE_NO_WARNINGS "%~dp0vendor\discforge\native\engine_memory_test.cpp" /Fe:engine-memory-test.exe /link ole32.lib oleaut32.lib shlwapi.lib uuid.lib
set "FILMDISK_BUILD_RESULT=%errorlevel%"
popd
exit /b %FILMDISK_BUILD_RESULT%
