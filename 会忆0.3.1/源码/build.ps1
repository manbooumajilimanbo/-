param([switch]$Check,[switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root '构建'
[IO.Directory]::CreateDirectory($work) | Out-Null
$env:TEMP=$work
$env:TMP=$work
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $framework 'csc.exe'
$wpf=Join-Path $framework 'WPF'
$refs=@("/r:$wpf\PresentationCore.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\WindowsBase.dll",
 '/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Net.Http.dll',
 '/r:System.Security.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll',
 '/r:System.IO.Compression.FileSystem.dll','/r:System.Runtime.Serialization.dll',
 "/r:$root\Microsoft.Web.WebView2.Core.dll","/r:$root\Microsoft.Web.WebView2.Wpf.dll")
$metadata=Get-ChildItem -Path "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" -File |Sort-Object FullName -Descending |Select-Object -First 1
if(!$metadata){throw '生成带配图文字识别功能的版本需要 Windows 10/11 SDK。'}
$refs+=@("/r:$($metadata.FullName)","/r:$framework\System.Runtime.WindowsRuntime.dll","/r:$framework\System.Runtime.dll","/r:$framework\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$framework\System.Threading.Tasks.dll")
$options=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/resource:Home.xaml,Home.xaml','/win32icon:brand.ico')
Push-Location -LiteralPath $PSScriptRoot
try{
 $files=@(Get-ChildItem -Filter *.cs -File | Where-Object {$_.Name -notlike '*Proof.cs'} | ForEach-Object Name)
 if($Check){
  $test=Join-Path $work 'check'
  [IO.Directory]::CreateDirectory($test) | Out-Null
  foreach($dll in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll'){
   Copy-Item -LiteralPath (Join-Path $root $dll) -Destination $test -Force
  }
  $proofs=@(Get-ChildItem -Filter '*Proof.cs' -File | ForEach-Object Name)
  & $csc @options /target:exe /define:CHECK "/out:$test\Check.exe" @refs @files @proofs
  if($LASTEXITCODE){throw '测试编译失败'}
  if(!$BuildOnly){
   Push-Location -LiteralPath $test
   try{& "$test\Check.exe" --check; if($LASTEXITCODE){throw '测试失败'}}finally{Pop-Location}
  }
 }else{
  & $csc @options /target:winexe "/out:$root\会忆0.3.1.exe" @refs @files
  if($LASTEXITCODE){throw '编译失败'}
  Copy-Item -LiteralPath '使用说明.txt' -Destination $root -Force
  $smoke=Start-Process -FilePath "$root\会忆0.3.1.exe" -WorkingDirectory $work -WindowStyle Hidden -ArgumentList '--check' -PassThru -Wait
  if($smoke.ExitCode){throw '启动测试失败'}
 }
}finally{Pop-Location}