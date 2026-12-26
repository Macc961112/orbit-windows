@echo off
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /target:winexe /out:Orbit.exe /platform:x64 /win32icon:Orbit.ico /optimize+ /lib:"%fx%\WPF" /r:Microsoft.CSharp.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll Orbit.cs Extra.cs Inicio.cs Desktop.cs GameMode.cs
