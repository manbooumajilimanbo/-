[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Payload,
    [Parameter(Mandatory=$true)][string]$Icon,
    [Parameter(Mandatory=$true)][string]$Output
)
$ErrorActionPreference = 'Stop'
$folder = Get-Item -LiteralPath $Payload
$brand = Get-Item -LiteralPath $Icon
$dest = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if (-not $folder.PSIsContainer -or $folder.Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw '请提供独立的平铺发行目录。'
}
if ($brand.PSIsContainer -or $brand.Extension -ne '.ico') { throw '需要应用图标 .ico 文件。' }
if ([IO.Path]::GetExtension($dest) -ne '.exe' -or (Test-Path -LiteralPath $dest)) {
    throw '请为安装器指定新的 .exe 输出文件。'
}
$names = @('会忆0.3.1.exe', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.Wpf.dll',
    'WebView2Loader.dll', 'LICENSE', 'WebView2-LICENSE.txt', 'WebView2-NOTICE.txt', '使用说明.txt')
$entries = @(Get-ChildItem -LiteralPath $folder.FullName -Force)
if ($entries.Count -ne $names.Count -or
    ($entries | Where-Object { $_.PSIsContainer -or $_.Length -eq 0 -or
        $_.Attributes -band [IO.FileAttributes]::ReparsePoint -or $_.Name -cnotin $names })) {
    throw '发行目录只能包含八个非空文件，请核对名称并移除多余数据。'
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$options = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
    '/r:Microsoft.CSharp.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xaml.dll',
    "/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",
    "/win32icon:$($brand.FullName)","/resource:$($brand.FullName),Brand.ico","/out:$dest")
foreach ($file in $names) { $options += "/resource:$(Join-Path $folder.FullName $file),App.$file" }
& (Join-Path $framework 'csc.exe') @options (Join-Path $PSScriptRoot 'Setup.cs')
if ($LASTEXITCODE -ne 0) { throw '生成安装器失败。' }
Get-Item -LiteralPath $dest
