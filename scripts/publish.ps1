# 在 Windows 上一次打包 Windows 版和两种芯片的 Mac 版, 输出到 dist\
#   -Icons  重新生成 icon.ico / icon.icns (改了图标画法才需要)
# 需要 .NET 10 SDK 和 Node.js
param([switch]$Icons)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\env.ps1"
$root = Split-Path $PSScriptRoot
$app = "$root\src\Evo80Studio"; $proj = "$app\Evo80Studio.csproj"; $dist = "$root\dist"; $tmp = "$app\obj\pack"
$version = ([xml](Get-Content $proj -Raw)).Project.PropertyGroup[0].Version
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Force $dist, "$tmp\icon", "$tmp\licenses" | Out-Null

if ($Icons) {
    & $dotnet build $proj -c Release -v q -clp:ErrorsOnly; if ($LASTEXITCODE) { throw 'build failed' }
    Start-Process "$app\bin\Release\net10.0\Evo80Studio.exe" -ArgumentList '--icon', "`"$tmp\icon`"" -Wait
    node "$PSScriptRoot\pack.mjs" icon "$tmp\icon"; if ($LASTEXITCODE) { throw 'icon failed' }
}
foreach ($rid in 'win-x64', 'osx-arm64', 'osx-x64') {
    "== $rid"
    & $dotnet publish $proj -c Release -r $rid -o "$tmp\$rid" -v q -clp:ErrorsOnly; if ($LASTEXITCODE) { throw "$rid failed" }
}

# 随程序附带本项目和各依赖的许可证原文
$nuget = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$HOME\.nuget\packages" }
Copy-Item "$root\LICENSE" "$tmp\licenses\LICENSE.txt"; Copy-Item "$root\THIRD-PARTY-NOTICES.md" "$tmp\licenses"
foreach ($p in 'hidsharp', 'avalonia.angle.windows.natives', 'skiasharp.nativeassets.win32', 'harfbuzzsharp.nativeassets.win32', 'microsoft.netcore.app.runtime.win-x64') {
    $found = Get-ChildItem "$nuget\$p" -Recurse -File -Include 'LICENSE*', 'THIRD-PARTY-NOTICES*'
    if (-not $found) { throw "no license found for $p" }
    foreach ($f in $found) { Copy-Item $f.FullName "$tmp\licenses\$p-$($f.BaseName).txt" }
}

$win = "$tmp\EVO80 Studio"; New-Item -ItemType Directory -Force $win | Out-Null
Copy-Item "$tmp\win-x64\*" $win -Exclude *.pdb; Copy-Item "$root\tools\Fix-Interception.ps1" $win -Force; Copy-Item "$tmp\licenses" $win -Recurse
Compress-Archive -Path $win -DestinationPath "$dist\EVO80-Studio-Windows-x64.zip" -Force
foreach ($m in @('osx-arm64', 'AppleSilicon'), @('osx-x64', 'Intel')) {
    node "$PSScriptRoot\pack.mjs" mac "$tmp\$($m[0])" "$dist\EVO80-Studio-Mac-$($m[1]).zip" $version "$tmp\licenses"; if ($LASTEXITCODE) { throw 'pack failed' }
}
Get-ChildItem $dist -Filter *.zip | ForEach-Object { '{0,8:N1} MB  {1}' -f ($_.Length / 1MB), $_.Name }
