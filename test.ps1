param([string]$p="$HOME\AppData\Local\Playnite")
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /debug /nologo /platform:x86 /r:$fx\WPF\PresentationFramework.dll /r:$fx\WPF\PresentationCore.dll /r:$fx\WPF\WindowsBase.dll /r:$fx\System.Xaml.dll Test.cs
if(!$LASTEXITCODE){.\Test.exe "$p" "$pwd\InstantMenus\InstantMenus.dll"}

if ($LASTEXITCODE) {throw "Scrolling test failed"}
