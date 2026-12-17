$ErrorActionPreference='Stop'
$root = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$compiler = "$root\csc.exe"
$refs = @('System','System.Core','System.Windows.Forms','System.Drawing','System.Xaml','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase') | ForEach-Object { "/reference:$root\$_.dll" }
Push-Location -LiteralPath $PSScriptRoot
try {
& $compiler /nologo /target:exe /main:AraSync.Tests /platform:x64 /optimize+ /codepage:65001 /out:Tests.exe @refs /resource:Main.xaml,AraSync.Main.xaml Device.cs Logic.cs Tray.cs Program.cs Tests.cs
if($LASTEXITCODE){throw 'Compilatie mislukt.'}
& .\Tests.exe
if($LASTEXITCODE -ne 0){throw "Tests mislukt."}
} finally { Pop-Location }
