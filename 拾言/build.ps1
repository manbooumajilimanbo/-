param([switch]$Check, [string]$WebViewPackage)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {
    throw '请在 64 位 Windows 上使用 PowerShell 7 x64。'
}
$dist = Join-Path $PSScriptRoot 'dist'
$work = Join-Path $dist ('build-' + [Guid]::NewGuid().ToString('N'))
$stage = Join-Path $work 'package'
[IO.Directory]::CreateDirectory($stage) | Out-Null
$version = '1.0.3967.48'
$sha256 = 'C66357AC7F324EC9BCAFE5241706A023B4122D8C22300C31DE4B0EB220DB689E'
if (!$WebViewPackage) {
    $WebViewPackage = Join-Path $dist "Microsoft.Web.WebView2.$version.nupkg"
    if (!(Test-Path -LiteralPath $WebViewPackage)) {
        $download = Join-Path $work 'webview2.nupkg'
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $download -MaximumRetryCount 2
        if ((Get-FileHash -LiteralPath $download).Hash -ne $sha256) { throw 'WebView2 包校验失败' }
        [IO.File]::Copy($download, $WebViewPackage)
    }
}
$pkg = (Get-Item -LiteralPath $WebViewPackage).FullName
if ((Get-FileHash -LiteralPath $pkg).Hash -ne $sha256) { throw 'WebView2 包校验失败，请检查版本和来源。' }
$deps = [ordered]@{
    'Microsoft.Web.WebView2.Core.dll' = 'lib/net462/Microsoft.Web.WebView2.Core.dll'
    'Microsoft.Web.WebView2.Wpf.dll'  = 'lib/net462/Microsoft.Web.WebView2.Wpf.dll'
    'WebView2Loader.dll'             = 'runtimes/win-x64/native/WebView2Loader.dll'
    'WebView2-LICENSE.txt'           = 'LICENSE.txt'
    'WebView2-NOTICE.txt'            = 'NOTICE.txt'
}
$archive = [IO.Compression.ZipFile]::OpenRead($pkg)
try {
    foreach ($name in $deps.Keys) {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry($deps[$name]), (Join-Path $stage $name))
    }
} finally { $archive.Dispose() }

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
$refs = @(
    "/r:$wpf\PresentationCore.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\WindowsBase.dll",
    '/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Net.Http.dll',
    '/r:System.Security.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Runtime.Serialization.dll',"/r:$stage\Microsoft.Web.WebView2.Core.dll","/r:$stage\Microsoft.Web.WebView2.Wpf.dll"
)
$files = @('Audio.cs','Main.cs','Dialogs.cs','Core.cs','Flow.cs','Visuals.cs','Writing.cs',
           'MeetingNotes.cs','Hotspots.cs','Video.cs','Markdown.cs','ArticlePhotos.cs',
           'Research.cs','Canvas.cs','CardEditor.cs','ExportUI.cs','Web.cs','Workspace.cs')
$options = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/resource:Home.xaml,Home.xaml','/win32icon:brand.ico')
$setupName = 'Shiyan-3.0-Setup-win-x64.exe'
$zipName = 'Shiyan-3.0-Portable-win-x64.zip'
$setup = Join-Path $work $setupName
$zip = Join-Path $work $zipName
$names = @('拾言3.0.exe','使用说明.txt','LICENSE') + @($deps.Keys)
Push-Location -LiteralPath $PSScriptRoot
try {
    Copy-Item -LiteralPath '使用说明.txt','LICENSE' -Destination $stage
    & $csc @options /target:winexe "/out:$stage\拾言3.0.exe" @refs @files
    if ($LASTEXITCODE) { throw '主程序编译失败' }
    $resources = for ($i=0; $i -lt $names.Count; $i++) {
        "/resource:$stage\$($names[$i]),file$i"
    }
    & $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:brand.ico "/out:$setup" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll @resources Setup.cs
    if ($LASTEXITCODE) { throw '安装程序编译失败' }
    # Only the eight named, clean files can be distributed.
    $archive = [IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try {
        foreach ($name in $names) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $stage $name), $name) | Out-Null
        }
    } finally { $archive.Dispose() }
    if ($Check) {
        $test = Join-Path $work 'check'
        $install = Join-Path $test '安装 测试'
        [IO.Directory]::CreateDirectory($test) | Out-Null
        foreach ($name in $deps.Keys) { Copy-Item -LiteralPath (Join-Path $stage $name) -Destination $test }
        & $csc @options /target:exe /define:CHECK "/out:$test\Check.exe" @refs @files Proof.cs
        if ($LASTEXITCODE) { throw '测试编译失败' }
        & $csc /nologo /target:exe /codepage:65001 "/out:$test\VerifySetup.exe" /r:System.Windows.Forms.dll VerifySetup.cs
        if ($LASTEXITCODE) { throw '安装测试编译失败' }
        Push-Location -LiteralPath $test
        try {
            & "$test\Check.exe" --check
            if ($LASTEXITCODE) { throw '应用测试失败' }
            & "$test\VerifySetup.exe" $setup $install $test
            if ($LASTEXITCODE) { throw '安装测试失败' }
            $link = (New-Object -ComObject WScript.Shell).CreateShortcut("$test\拾言3.0.lnk")
            if ($link.TargetPath -ne "$install\拾言3.0.exe") { throw '快捷方式路径有误' }
            [IO.Compression.ZipFile]::ExtractToDirectory($zip,"$test\portable")
            foreach ($folder in @($install,"$test\portable")) {
                if (@(Get-ChildItem -LiteralPath $folder -Force).Count -ne $names.Count) { throw '文件数量有误' }
                foreach ($name in $names) {
                    if ((Get-FileHash -LiteralPath "$stage\$name").Hash -ne (Get-FileHash -LiteralPath "$folder\$name").Hash) {
                        throw "文件不一致 $name"
                    }
                }
            }
            Write-Output 'Installer / shortcut / portable PASS'
        } finally { Pop-Location }
    }
    $hashes = foreach ($asset in @($setup, $zip)) {
        $hash = (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $([IO.Path]::GetFileName($asset))"
    }
    Copy-Item -LiteralPath $setup,$zip -Destination $dist -Force
    $hashes | Set-Content -LiteralPath "$dist\SHA256SUMS.txt" -Encoding ascii
    Write-Output "完成 $dist"
} finally { Pop-Location }
