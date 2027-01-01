# 点引用后用 $dotnet 调用 .NET SDK: 项目内有便携版 (.tools\dotnet) 就用它, 否则用系统安装的
$local = Join-Path $PSScriptRoot '..\.tools\dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
if (Test-Path "$local\dotnet.exe") {
    $env:DOTNET_ROOT = (Resolve-Path $local).Path; $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $env:NUGET_PACKAGES = Join-Path (Split-Path $env:DOTNET_ROOT) 'nuget'
    $dotnet = "$env:DOTNET_ROOT\dotnet.exe"
} else { $dotnet = 'dotnet' }
