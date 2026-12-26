@echo off
cd /d "%~dp0"
call build.bat sessiz
if errorlevel 1 goto hata
"%CSC%" /nologo /codepage:65001 /target:winexe /out:Setup.exe /win32manifest:app.manifest /win32icon:app.ico /resource:Setup.xaml,Setup.xaml /resource:DerinTemizlik.exe,DerinTemizlik.exe /resource:DerinTemizlik.exe.config,DerinTemizlik.exe.config /lib:"%FW%WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Core.dll /r:Microsoft.CSharp.dll Setup.cs
if errorlevel 1 goto hata
echo Hazir: Setup.exe
pause
exit /b 0
:hata
echo DERLEME HATASI
pause
exit /b 1
