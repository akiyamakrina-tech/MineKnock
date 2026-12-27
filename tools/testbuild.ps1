#requires -Version 7.2
param([string]$Output="build/lab")
$ErrorActionPreference="Stop"
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
$fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$refs=@("WindowsBase","PresentationCore","PresentationFramework","UIAutomationClient","UIAutomationTypes","UIAutomationProvider")|ForEach-Object {"/r:$fx\WPF\$_.dll"}
$opt=@("/nologo","/utf8output","/codepage:65001","/target:exe","/platform:x64","/optimize+","/warn:4","/r:System.Xaml.dll","/r:System.Drawing.dll","/r:System.Security.dll","/r:System.Web.Extensions.dll","/win32manifest:src\app.manifest")
[void](New-Item -ItemType Directory -Path $Output -Force)
$texts=@('/resource:LICENSE,Redstone.Files.MineKnock-Community.txt','/resource:第三方说明.txt,Redstone.Files.MineKnock-4-第三方说明.txt','/resource:licenses/EasyTier-LGPL-3.0.txt,Redstone.Files.LICENSE.txt','/resource:licenses/GPL-3.0.txt,Redstone.Files.GPL-3.0.txt')
$source=@(Get-ChildItem -LiteralPath src -Filter "*.cs" -File | Sort-Object Name | ForEach-Object {$_.FullName})
function Build-TestBinary([string]$Name,[string]$Main,[string]$Defines,[string[]]$Tests) {
 & "$fx\csc.exe" @opt @refs "/define:$Defines" "/main:$Main" "/out:$Output\$Name.exe" @texts @source tests\LabMode.cs @Tests
 if($LASTEXITCODE){throw "Test build failed. $Name"}
}
Build-TestBinary "Desk" "Redstone.WindowTest" "LAB" @("tests\Window.cs")
Build-TestBinary "Node" "Redstone.Node" "LAB" @("tests\Node.cs")
if(Test-Path tests\Checks.cs){Build-TestBinary "Checks" "Redstone.Checks" "LAB" @("tests\Checks.cs")}
if(Test-Path tests\Preview.cs){Build-TestBinary "Preview" "Redstone.Preview" "LAB;PREVIEW" @("tests\Preview.cs")}
& "$fx\csc.exe" @opt @refs "/out:$Output\ReleaseCheck.exe" tests\ReleaseCheck.cs
if($LASTEXITCODE){throw 'ReleaseCheck build failed'}
Build-TestBinary "Boundaries" "Redstone.Boundaries" "LAB" @("tests\Boundaries.cs")
