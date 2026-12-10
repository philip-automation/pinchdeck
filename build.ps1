# Builds Pinchdeck.exe with the C# compiler that is part of Windows. No SDK, no packages, no downloads.
#   .\build.ps1            -> bin\Pinchdeck.exe
#   .\build.ps1 -Test      also builds and runs the tests
#   .\build.ps1 -Demo      also builds the version that draws the pictures for the README
param([string]$Out = "$PSScriptRoot\bin", [switch]$Test, [switch]$Demo)
$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force $Out | Out-Null

$refs = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'Microsoft.CSharp.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\UIAutomationTypes.dll' |
  ForEach-Object { "/r:$fx\$_" }
$src = Get-ChildItem "$PSScriptRoot\src" -Filter *.cs | ForEach-Object FullName
$common = @('/nologo', '/optimize+', '/platform:anycpu', '/codepage:65001', '/warn:4', '/nowarn:0649,0169,0414', "/resource:$PSScriptRoot\src\logo.png,logo.png") + $refs
$exe = "/win32manifest:$PSScriptRoot\src\app.manifest", "/win32icon:$PSScriptRoot\src\app.ico"

& "$fx\csc.exe" /target:winexe "/out:$Out\Pinchdeck.exe" $exe $common $src
if ($LASTEXITCODE) { throw 'The build failed.' }
"Built $Out\Pinchdeck.exe ($([math]::Round((Get-Item "$Out\Pinchdeck.exe").Length / 1KB)) KB)"

if ($Test) {
  & "$fx\csc.exe" /target:exe "/out:$Out\Pinchdeck.Tests.exe" /main:Pinchdeck.Tests $common $src "$PSScriptRoot\tests\Tests.cs"
  if ($LASTEXITCODE) { throw 'The test build failed.' }
  & "$Out\Pinchdeck.Tests.exe"
  if ($LASTEXITCODE) { throw "$LASTEXITCODE tests failed." }
}
if ($Demo) {
  & "$fx\csc.exe" /target:winexe "/out:$Out\Pinchdeck.Demo.exe" /main:Pinchdeck.Demo /define:DEMO $exe $common $src "$PSScriptRoot\tools\Demo.cs"
  if ($LASTEXITCODE) { throw 'The demo build failed.' }
}
