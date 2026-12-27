#requires -Version 7.4
[CmdletBinding(DefaultParameterSetName='Archive')]
param(
 [Parameter(ParameterSetName='Archive')][string]$Archive,
 [Parameter(ParameterSetName='Archive')][switch]$Fetch,
 [Parameter(ParameterSetName='Bundle',Mandatory)][string]$FromBundle,
 [string]$Output='dist'
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(-not $IsWindows -or -not [Environment]::Is64BitProcess){throw 'Use 64-bit PowerShell 7 for Windows.'}
$root=Split-Path $PSScriptRoot -Parent
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$archiveHash='76B2B9F0E47AEAC7777582253BA8092018FAD71F33F71A73153CA9890311CCD4'
$uri='https://github.com/EasyTier/EasyTier/releases/download/nightly/easytier-windows-x86_64-v2.7.2.zip'
$expected=@(
 @('easytier-core.exe',23774720,'5EA8C6C465ED489813FA4FEFA95139C2F606484F02F7C0CA3C4AD007DA6B11AB'),
 @('easytier-cli.exe',6449664,'1C55D603A6C2CAC514E847C208357705D0960E2EC48DE0EA5AA40007DB6BE1EE')
)
function Get-BytesHash([byte[]]$Bytes){[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes))}
function Import-Compiler {
 if(-not ('BuildCompiler' -as [type])){
  $references=@(Get-ChildItem "$PSHOME\ref" -Filter '*.dll' -File | ForEach-Object {$_.FullName})
  $references+=@("$PSHOME\Microsoft.CodeAnalysis.dll","$PSHOME\Microsoft.CodeAnalysis.CSharp.dll")
  Add-Type -Path (Join-Path $PSScriptRoot 'BuildCompiler.cs') -ReferencedAssemblies $references -CompilerOptions '/nowarn:1701,1702'
 }
}
function Write-Compressed([string]$Target,[byte[]]$Bytes){
 $file=[IO.File]::Create($Target)
 try{
  $zip=[IO.Compression.GZipStream]::new($file,[IO.Compression.CompressionLevel]::Optimal)
  try{$zip.Write($Bytes,0,$Bytes.Length)}finally{$zip.Dispose()}
 }finally{$file.Dispose()}
}
Import-Compiler
$dest=[IO.Path]::GetFullPath($Output,$PWD.ProviderPath)
$temp=Join-Path $dest '.build'
[void][IO.Directory]::CreateDirectory($temp)
$source=$null
$names=[Collections.Generic.List[string]]::new()
$paths=[Collections.Generic.List[string]]::new()
try{
 if($PSCmdlet.ParameterSetName -eq 'Archive'){
  if(-not $Archive){$Archive=Join-Path $root '.deps/easytier-windows.zip'}
  if($Fetch -and -not (Test-Path -LiteralPath $Archive)){
   [void][IO.Directory]::CreateDirectory((Split-Path ([IO.Path]::GetFullPath($Archive,$PWD.ProviderPath)) -Parent))
   $candidate=Join-Path $temp 'download.zip'
   Invoke-WebRequest -Uri $uri -OutFile $candidate
   if((Get-FileHash -LiteralPath $candidate).Hash -ne $archiveHash){throw 'Nightly has changed. Use the pinned archive or -FromBundle.'}
   [IO.File]::Copy($candidate,[IO.Path]::GetFullPath($Archive,$PWD.ProviderPath),$false)
  }
  if((Get-FileHash -LiteralPath $Archive).Hash -ne $archiveHash){throw 'Wrong archive. See README.'}
  $source=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).ProviderPath)
 }
 foreach($info in $expected){
  $name,$length,$hash=$info
  if($source){
   $entry=$source.GetEntry("easytier-windows-x86_64/$name")
   if($null -eq $entry -or $entry.Length -ne $length){throw "Invalid entry $name"}
   $stream=$entry.Open()
   try{$bytes=[byte[]]::new($length);$stream.ReadExactly($bytes,0,$length)}finally{$stream.Dispose()}
  }else{
   $bytes=[BuildCompiler]::Recover((Resolve-Path -LiteralPath $FromBundle).ProviderPath,$name,$length)
  }
  if((Get-BytesHash $bytes) -ne $hash){throw "Unexpected EasyTier binary $name"}
  $packed=Join-Path $temp "$name.gz"
  Write-Compressed $packed $bytes
  $names.Add($name);$paths.Add($packed)
 }
}finally{if($null -ne $source){$source.Dispose()}}
$notices=[ordered]@{
 'LICENSE.txt'='licenses/EasyTier-LGPL-3.0.txt'
 'GPL-3.0.txt'='licenses/GPL-3.0.txt'
 'MineKnock-Community.txt'='LICENSE'
 'MineKnock-4-第三方说明.txt'='第三方说明.txt'
}
$compiled=[Collections.Generic.List[string]]::new()
foreach($pair in $notices.GetEnumerator()){
 $name=$pair.Key
 $text=[IO.File]::ReadAllText((Join-Path $root $pair.Value))
 $text=$text.Replace([string][char]13,'')
 $bytes=[Text.Encoding]::UTF8.GetBytes($text)
 $packed=Join-Path $temp "$name.gz"
 Write-Compressed $packed $bytes
 $names.Add($name);$paths.Add($packed)
 $compiled.Add('new Asset("'+$name+'","'+(Get-BytesHash $bytes)+'",'+$bytes.Length+')')
}
$generated='namespace Redstone { internal sealed partial class RuntimeFiles { static readonly Asset[] Assets = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(Programs, new Asset[]{'+($compiled -join ',')+'})); } }'
[IO.File]::WriteAllText((Join-Path $temp 'Assets.g.cs'),$generated,[Text.UTF8Encoding]::new($false))
$wpf=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {Join-Path $fx "WPF\$_.dll"}
$iconMaker=Join-Path $temp 'IconWriter.exe'
$iconArgs=$wpf|ForEach-Object {"/r:$_"}
& "$fx\csc.exe" /nologo /utf8output /codepage:65001 /target:exe /platform:x64 /r:System.Xaml.dll @iconArgs "/out:$iconMaker" (Join-Path $root 'src/Art.cs') (Join-Path $PSScriptRoot 'IconWriter.cs')
if($LASTEXITCODE){throw 'Icon build failed.'}
& $iconMaker (Join-Path $temp 'icon.ico')
if($LASTEXITCODE){throw 'Icon generation failed.'}
$refs=@('mscorlib','System','System.Core','System.Xaml','System.Security','System.Web.Extensions','System.Xml','System.Drawing','System.IO.Compression')|ForEach-Object {Join-Path $fx "$_.dll"}
$refs+=$wpf
$app=Join-Path $temp 'MineKnock.exe'
[BuildCompiler]::Compile($root,$app,$temp,$names.ToArray(),$paths.ToArray(),[string[]]$refs)
foreach($info in $expected){
 if((Get-BytesHash ([BuildCompiler]::Recover($app,$info[0],$info[1]))) -ne $info[2]){throw 'Final packaged engine differs.'}
}
$final=Join-Path $dest 'MineKnock.exe'
[IO.File]::Copy($app,$final,$true)
$sum=(Get-FileHash -LiteralPath $final).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $dest 'SHA256SUMS.txt'),"$sum  MineKnock.exe"+[char]10,[Text.UTF8Encoding]::new($false))
Write-Output "OK $sum  MineKnock.exe"
