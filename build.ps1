param([string]$Playnite = "$HOME\AppData\Local\Playnite")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/r:$Playnite\Playnite.SDK.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll")
& "$fx\csc.exe" /nologo /target:library /out:InstantMenus\InstantMenus.dll @refs InstantMenus.cs QuickMenu.cs Motion.cs Preferences.cs
if ($LASTEXITCODE) {throw 'Build failed'}
& "$fx\csc.exe" /nologo /out:Check.exe @refs Check.cs
if ($LASTEXITCODE) {throw 'Test build failed'}
& .\Check.exe "$Playnite\Playnite.SDK.dll" "$pwd\InstantMenus\InstantMenus.dll"
if ($LASTEXITCODE) {throw 'Menu check failed'}
& "$Playnite\Toolbox.exe" pack "$pwd\InstantMenus" "$pwd"

if ($LASTEXITCODE) {throw "Packaging failed"}
