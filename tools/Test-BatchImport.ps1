#requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$DebugExe)
$ErrorActionPreference = 'Stop'
$exe = [IO.Path]::GetFullPath($DebugExe)
if (-not [IO.File]::Exists($exe)) { throw "Не найден Debug EXE: $exe" }
$assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom($exe)
if ($null -eq $assembly.GetType('time_schedule.BatchTaskSmoke', $false)) {
    throw 'Этот EXE не содержит Debug-диагностику пакета. Не запускаем его.'
}

function New-TestFolder {
    $path = [IO.Path]::Combine([IO.Path]::GetTempPath(), "TimeSchedule-batch-smoke-" + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($path)
    Write-Host "Изолированная папка: $path"
    return $path
}
function Start-Test([string]$Mode, [string]$Folder) {
    return Start-Process -FilePath $exe -ArgumentList "$Mode `"$Folder`"" -PassThru
}
function Wait-Test($Process, [string]$Folder) {
    if (-not $Process.WaitForExit(120000)) { throw "Не завершилось диагностическое испытание PID $($Process.Id). Папка: $Folder" }
    if ($Process.ExitCode -ne 0) {
        Get-ChildItem -LiteralPath $Folder -Filter 'smoke-*.log' | ForEach-Object { Get-Content -LiteralPath $_.FullName -Encoding UTF8 }
        throw "FAIL: код $($Process.ExitCode), папка $Folder"
    }
}
# Синтаксический разбор обоих скриптов в реальном Windows PowerShell 5.1.
foreach ($name in @('TimeScheduleMaintenance.ps1','Test-BatchImport.ps1')) {
    $tokens = $null; $parseErrors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $name), [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -ne 0) { throw ($parseErrors | Out-String) }
}

$single = New-TestFolder
Wait-Test (Start-Test '--batch-smoke' $single) $single
$parallel = New-TestFolder
$p1 = Start-Test '--batch-smoke-worker' $parallel
$p2 = Start-Test '--batch-smoke-worker' $parallel
Wait-Test $p1 $parallel
Wait-Test $p2 $parallel
Wait-Test (Start-Test '--batch-smoke-verify' $parallel) $parallel

# Преднамеренное внешнее завершение исключительно процессов, созданных этим сценарием
# в новых тестовых папках. Не используется для режима обслуживания.
foreach ($phase in @('before','after')) {
    $folder = New-TestFolder
    $p = Start-Test "--batch-smoke-pause-$phase" $folder
    $signal = Join-Path $folder 'paused.flag'
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while (-not [IO.File]::Exists($signal) -and -not $p.HasExited -and $watch.ElapsedMilliseconds -lt 120000) {
        Start-Sleep -Milliseconds 100
    }
    if (-not [IO.File]::Exists($signal) -or $p.HasExited) {
        throw "Не достигнута точка $phase; PID $($p.Id), папка $folder"
    }
    Stop-Process -Id $p.Id -Force
    if (-not $p.WaitForExit(30000)) { throw "Тестовый процесс не завершился; PID $($p.Id)" }
    Wait-Test (Start-Test "--batch-smoke-check-crash-$phase" $folder) $folder
}
Write-Host 'PASS: сервис, конкуренция, ошибки до/после HEAD и аварийное завершение в обеих точках.'
Write-Host 'Тестовые папки оставлены для анализа. Испытания Excel/WinForms/SMB выполняются отдельно.'
