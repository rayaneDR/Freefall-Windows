$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $net = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
    & "$net\csc.exe" /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /out:..\Freefall.exe /win32icon:Freefall.ico /resource:Popover.xaml,Window.xaml "/lib:$net\WPF" /resource:Setup.xaml,Setup.xaml /reference:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Speech.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll,System.Security.dll Freefall.cs Setup.cs Speech.cs Desktop.cs Hands.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
} finally { Pop-Location }
