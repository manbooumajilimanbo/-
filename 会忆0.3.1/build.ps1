param([switch]$Check, [string]$WebViewPackage)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {
    throw '请在 64 位 Windows 上使用 PowerShell 7 x64。'
}
$dist = Join-Path $PSScriptRoot 'dist'
$work = Join-Path $dist ('build-' + [Guid]::NewGuid().ToString('N'))
$stage = Join-Path $work 'app'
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

$source = Join-Path $stage '源码'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '源码') -Destination $source -Recurse
$assets = Join-Path $work 'payload'
[IO.Directory]::CreateDirectory($assets) | Out-Null
$setupName = 'Huiyi-0.3.1-Setup-win-x64.exe'
$zipName = 'Huiyi-0.3.1-Portable-win-x64.zip'
$setup = Join-Path $work $setupName
$zip = Join-Path $work $zipName
$exe = '会忆0.3.1.exe'
$names = @($exe, '使用说明.txt', 'LICENSE') + @($deps.Keys)
if ($Check) { & "$source\build.ps1" -Check }
& "$source\build.ps1"
Copy-Item -LiteralPath "$source\LICENSE" -Destination $stage
if ((Get-Item -LiteralPath "$stage\$exe").VersionInfo.ProductVersion -ne '0.3.1') {throw '程序版本号不匹配'}
foreach ($name in $names) { Copy-Item -LiteralPath "$stage\$name" -Destination $assets }
& "$PSScriptRoot\安装工具\build-setup.ps1" -Payload $assets -Icon "$source\brand.ico" -Output $setup | Out-Null
[IO.Compression.ZipFile]::CreateFromDirectory($assets,$zip,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
$unpacked = Join-Path $work 'unpacked'
$portable = Join-Path $work 'portable'
$test = Start-Process -FilePath $setup -ArgumentList ('--extract "'+$unpacked+'"') -WorkingDirectory $work -WindowStyle Hidden -PassThru -Wait
if ($test.ExitCode -ne 0) { throw '安装程序自检失败' }
[IO.Compression.ZipFile]::ExtractToDirectory($zip,$portable)
foreach ($folder in @($unpacked,$portable)) {
    if (@(Get-ChildItem -LiteralPath $folder -Force).Count -ne $names.Count) {throw '检查发行包内容时出现了额外文件'}
    foreach ($name in $names) {
        if ((Get-FileHash -LiteralPath "$assets\$name").Hash -ne (Get-FileHash -LiteralPath "$folder\$name").Hash) {throw "文件校验失败 $name"}
    }
    $smoke = Start-Process -FilePath "$folder\$exe" -ArgumentList '--check' -WorkingDirectory $work -WindowStyle Hidden -PassThru -Wait
    if ($smoke.ExitCode) {throw '发行包启动失败'}
}
$hashes = foreach ($asset in @($setup, $zip)) {
    $hash = (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($asset))"
}
Copy-Item -LiteralPath $setup,$zip -Destination $dist -Force
$hashes | Set-Content -LiteralPath "$dist\SHA256SUMS.txt" -Encoding ascii
Write-Output "已验证安装版和便携版，生成文件位于 $dist"
