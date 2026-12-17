$ErrorActionPreference='Stop'
$root = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$compiler = "$root\csc.exe"
$refs = @('System','System.Core','System.Windows.Forms','System.Drawing','System.Xaml','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase') | ForEach-Object { "/reference:$root\$_.dll" }
Push-Location -LiteralPath $PSScriptRoot
try {
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:AraSync.exe @refs /resource:Main.xaml,AraSync.Main.xaml Device.cs Logic.cs Tray.cs Program.cs
if($LASTEXITCODE){throw 'Compilatie mislukt.'}
} finally { Pop-Location }
