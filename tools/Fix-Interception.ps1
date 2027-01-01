# 停用 / 还原 Interception 键鼠过滤驱动 (keyboard.sys, mouse.sys)
#   无参数     只预演, 不改系统
#   -Apply     备份后停用 (需要管理员, 重启后生效)
#   -Restore   从备份还原 (需要管理员, 重启后生效)
# 只从键盘/鼠标类的 UpperFilters 里去掉这两个过滤驱动, 保留系统自带的
# kbdclass / mouclass, 不删除任何文件.
param([switch]$Apply, [switch]$Restore)
$ErrorActionPreference = 'Stop'

$backup = Join-Path $env:ProgramData 'Evo80Fix\interception-backup.json'
$classes = @(
    @{ Name = 'Keyboard'; Filter = 'keyboard'; Must = 'kbdclass'; Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e96b-e325-11ce-bfc1-08002be10318}' },
    @{ Name = 'Mouse';    Filter = 'mouse';    Must = 'mouclass'; Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e96f-e325-11ce-bfc1-08002be10318}' }
)

if ($Apply -and $Restore) { throw '-Apply 和 -Restore 只能选一个' }
if ($Apply -or $Restore) {
    $me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw '请在管理员 PowerShell 中运行' }
}

if ($Restore) {
    $saved = Get-Content -LiteralPath $backup -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($c in $classes) {
        $old = [string[]]$saved.($c.Name)
        if ($old -notcontains $c.Must) { throw "备份内容异常, 缺少 $($c.Must), 未还原" }
        Set-ItemProperty -LiteralPath $c.Path -Name UpperFilters -Value $old -Type MultiString
        "$($c.Name): 已还原为 [$($old -join ', ')]"
    }
    '请重启电脑使还原生效。'
    return
}

# 先算好并检查全部改动, 都通过才写入
$plan = foreach ($c in $classes) {
    $driver = Join-Path $env:WINDIR "System32\drivers\$($c.Filter).sys"
    $old = [string[]](Get-ItemProperty -LiteralPath $c.Path).UpperFilters
    if ($old -contains $c.Filter) {
        $product = (Get-Item -LiteralPath $driver).VersionInfo.ProductName
        if ($product -ne 'Interception') { throw "$driver 不是 Interception ($product), 已中止" }
    }
    $new = [string[]]@($old | Where-Object { $_ -ne $c.Filter })
    if ($new -notcontains $c.Must) { throw "$($c.Name) 改动后会缺少 $($c.Must), 已中止" }
    [pscustomobject]@{ Class = $c; Old = $old; New = $new; Changed = ($old.Count -ne $new.Count) }
}
foreach ($p in $plan) { "$($p.Class.Name): [$($p.Old -join ', ')] -> [$($p.New -join ', ')]" }

if (-not ($plan | Where-Object Changed)) { 'Interception 没有启用, 无需改动。'; return }
if (-not $Apply) { '以上是预演, 没有改动系统。'; return }

if (-not (Test-Path -LiteralPath $backup)) {
    New-Item -ItemType Directory -Force (Split-Path $backup) | Out-Null
    @{ Keyboard = $plan[0].Old; Mouse = $plan[1].Old } | ConvertTo-Json | Out-File -LiteralPath $backup -Encoding utf8
}
foreach ($p in $plan) { Set-ItemProperty -LiteralPath $p.Class.Path -Name UpperFilters -Value $p.New -Type MultiString }
"已停用, 备份在 $backup"
'请重启电脑使改动生效。'
