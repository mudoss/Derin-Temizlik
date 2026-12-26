@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
for %%I in ("%CSC%") do set FW=%%~dpI
"%CSC%" /nologo /codepage:65001 /target:winexe /out:DerinTemizlik.exe /win32manifest:app.manifest /win32icon:app.ico /resource:Ui.xaml,Ui.xaml /lib:"%FW%WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Xml.dll Motor.cs Ui.cs Uwp.cs Ayar.cs Gorunum.cs Sonuc.cs Sutun.cs
if errorlevel 1 goto hata
echo Hazir: DerinTemizlik.exe
if "%~1"=="" pause
exit /b 0
:hata
echo DERLEME HATASI
if "%~1"=="" pause
exit /b 1
