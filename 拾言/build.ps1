param([switch]$Check)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$frameworkName = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$framework = Join-Path $env:WINDIR "Microsoft.NET\$frameworkName\v4.0.30319"
$csc = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) {
    throw '未找到 .NET Framework C# 编译器。请安装 .NET Framework 4.8 Developer Pack。'
}
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$wpf = Join-Path $framework 'WPF'
$references = @(
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$framework\System.Xaml.dll",
    "/r:$framework\System.Web.Extensions.dll",
    "/r:$framework\System.Drawing.dll",
    "/r:$framework\System.Net.Http.dll",
    "/r:$framework\System.Security.dll",
    "/r:$framework\System.IO.Compression.dll",
    "/r:$framework\System.IO.Compression.FileSystem.dll"
)
$sources = @('Core.cs', 'MeetingNotes.cs', 'Flow.cs', 'Audio.cs', 'Visuals.cs', 'Video.cs', 'Hotspots.cs', 'Writing.cs', 'Markdown.cs', 'ArticlePhotos.cs', 'Main.cs', 'Dialogs.cs')
$app = Join-Path $dist '拾言.exe'
$icon = Join-Path $PSScriptRoot 'brand.ico'
& $csc /nologo /target:winexe /platform:anycpu "/out:$app" '/resource:Home.xaml,Home.xaml' '/optimize+' '/codepage:65001' "/win32icon:$icon" @references @sources
if ($LASTEXITCODE -ne 0) { throw '拾言主程序编译失败。' }
$setup = Join-Path $dist 'Shiyan-Setup.exe'
$guide = Join-Path $PSScriptRoot '使用说明.txt'
$installerReferences = @(
    "/r:$framework\System.Windows.Forms.dll",
    "/r:$framework\System.Drawing.dll",
    "/r:$framework\Microsoft.CSharp.dll"
)
$resources = @("/resource:$app,app", "/resource:$guide,guide")
& $csc /nologo /target:winexe "/out:$setup" "/win32icon:$icon" '/optimize+' '/codepage:65001' @installerReferences @resources 'Setup.cs'
if ($LASTEXITCODE -ne 0) { throw '安装向导编译失败。' }
Write-Output "构建完成：$app"
Write-Output "构建完成：$setup"

if ($Check) {
    $testDir = Join-Path $dist ('check-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $testDir | Out-Null
    $test = Join-Path $testDir 'Check.exe'
    $verify = Join-Path $testDir 'VerifySetup.exe'
    & $csc /nologo /target:exe /define:CHECK /codepage:65001 "/out:$test" /resource:Home.xaml,Home.xaml /optimize+ @references @sources Proof.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & $csc /nologo /target:exe /codepage:65001 "/out:$verify" /r:System.Windows.Forms.dll VerifySetup.cs
    if ($LASTEXITCODE) { throw 'Installer test compilation failed' }
    Push-Location -LiteralPath $testDir
    try {
        & $test --check
        if ($LASTEXITCODE) { throw 'Integration check failed' }
        $installDir = Join-Path $testDir 'install'
        & $verify $setup $installDir $testDir
        if ($LASTEXITCODE) { throw 'Installation check failed' }
        if ((Get-FileHash -LiteralPath $app).Hash -ne (Get-FileHash -LiteralPath (Join-Path $installDir '拾言.exe')).Hash) { throw 'Installed app differs' }
        Write-Output 'Installer PASS'
    } finally { Pop-Location }
}
