#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

# Состояние одного диалога; операции последовательно выполняются отдельным PowerShell.
$state = @{
    Process = $null; Output = $null; Errors = $null; Request = $null
    Busy = $false; Verified = $null; MarkerEnabled = $null
}
$backend = Join-Path $PSScriptRoot 'TimeScheduleMaintenance.ps1'
$folderPickerSource = Join-Path $PSScriptRoot 'MaintenanceFolderDialog.cs'
$powerShell = Join-Path $PSHOME 'powershell.exe'

function New-Label([string]$Text, [int]$X, [int]$Y, [int]$Width, [int]$Height = 24) {
    $control = New-Object System.Windows.Forms.Label
    $control.Text = $Text
    $control.SetBounds($X, $Y, $Width, $Height)
    return $control
}
function New-Button([string]$Text, [int]$X, [int]$Y, [int]$Width) {
    $control = New-Object System.Windows.Forms.Button
    $control.Text = $Text
    $control.SetBounds($X, $Y, $Width, 32)
    $control.UseVisualStyleBackColor = $true
    return $control
}

# Выбор области не зависит от расположения утилиты и текущего рабочего каталога.
$form = New-Object System.Windows.Forms.Form
$form.Text = 'TimeSchedule — техническое обслуживание'
$form.StartPosition = 'CenterScreen'
$form.AutoScaleMode = 'Font'
$form.ClientSize = [System.Drawing.Size]::new(780, 480)
$form.FormBorderStyle = 'FixedDialog'
$form.MaximizeBox = $false

$scopeLabel = New-Label 'Область обслуживания:' 16 18 180
$scope = New-Object System.Windows.Forms.ComboBox
$scope.DropDownStyle = 'DropDownList'
$scope.SetBounds(202, 16, 345, 28)
[void]$scope.Items.Add('Установка программы (все её экземпляры)')
[void]$scope.Items.Add('Хранилище задач (только выбранное)')
$scope.SelectedIndex = 0
$rootLabel = New-Label 'Каталог:' 16 60 180
$root = New-Object System.Windows.Forms.TextBox
$root.SetBounds(202, 57, 458, 28)
$browse = New-Button 'Обзор…' 668 54 96
$pathHint = New-Label '' 202 86 562 42
$groupLabel = New-Label 'Группа администраторов:' 16 135 182
$group = New-Object System.Windows.Forms.TextBox
$group.SetBounds(202, 132, 562, 28)
$groupHint = New-Label 'Необязательно; используется только при подготовке каталога.' 202 159 562
$check = New-Button 'Проверить состояние' 16 194 178
$initialize = New-Button 'Подготовить каталог' 202 194 178
$enable = New-Button 'Включить обслуживание' 388 194 183
$disable = New-Button 'Снять обслуживание' 579 194 185
$status = New-Label 'Состояние: не проверено' 16 238 748 28
$status.Font = [System.Drawing.Font]::new($form.Font, [System.Drawing.FontStyle]::Bold)
$journalTitle = New-Label 'Журнал действий (можно копировать):' 16 270 748
$journal = New-Object System.Windows.Forms.TextBox
$journal.Multiline = $true
$journal.ReadOnly = $true
$journal.ScrollBars = 'Both'
$journal.WordWrap = $false
$journal.SetBounds(16, 294, 748, 138)
$note = New-Label 'Закрытие клиентов выполняет сама программа. Готовность к замене файлов проверяет администратор средствами ОС.' 16 442 748 34
$form.Controls.AddRange(@($scopeLabel, $scope, $rootLabel, $root, $browse, $pathHint,
    $groupLabel, $group, $groupHint, $check, $initialize, $enable, $disable, $status,
    $journalTitle, $journal, $note))
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 200

# Изменение адреса или области аннулирует прежний результат проверки.
function Update-Controls {
    $hasRoot = -not [string]::IsNullOrWhiteSpace($root.Text)
    $editable = -not $state.Busy
    foreach ($control in @($scope, $root, $browse, $group)) { $control.Enabled = $editable }
    $check.Enabled = $editable -and $hasRoot
    $initialize.Enabled = $editable -and $hasRoot
    $enable.Enabled = $editable -and $hasRoot -and ($null -ne $state.Verified) -and ($state.MarkerEnabled -eq $false)
    $disable.Enabled = $editable -and $hasRoot -and ($null -ne $state.Verified) -and ($state.MarkerEnabled -eq $true)
    $form.UseWaitCursor = $state.Busy
}
function Set-Unknown {
    $state.Verified = $null
    $state.MarkerEnabled = $null
    $status.Text = 'Состояние: не проверено'
    $status.ForeColor = [System.Drawing.SystemColors]::ControlText
    Update-Controls
}
function Get-Request([string]$Action) {
    $path = $root.Text.Trim()
    if ($path -notmatch '^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)') {
        throw 'Укажите полный путь к каталогу: C:\... или \\сервер\ресурс\...'
    }
    $path = [IO.Path]::GetFullPath($path)
    $kind = if ($scope.SelectedIndex -eq 0) { 'Installation' } else { 'Storage' }
    $description = if ($kind -eq 'Installation') { 'Установка программы' } else { 'Хранилище задач' }
    return @{ Action = $Action; Scope = $kind; Root = $path; Description = $description; Group = $group.Text.Trim() }
}
function Write-Journal([string]$Text) {
    if (-not [string]::IsNullOrWhiteSpace($Text)) {
        $journal.AppendText($Text.TrimEnd() + [Environment]::NewLine)
        $journal.SelectionStart = $journal.TextLength
        $journal.ScrollToCaret()
    }
}
function Show-Error([string]$Message) {
    [void][System.Windows.Forms.MessageBox]::Show($form, $Message, 'TimeSchedule',
        [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Error)
}
function Confirm-Action($Request) {
    $question = switch ($Request.Action) {
        'Initialize' { 'Подготовить защищённый каталог меток? Если он уже существует, его ACL будет настроен заново. Проверьте группу администраторов и права родительской папки.' }
        'Enable' { if ($Request.Scope -eq 'Installation') {
                'Включить обслуживание установки? Все экземпляры из неё начнут штатное завершение; новые запуски будут запрещены.'
            } else { 'Включить обслуживание хранилища? Экземпляры с этим хранилищем начнут штатное завершение; его открытие будет запрещено.' } }
        'Disable' { 'Снять обслуживание и разрешить запуск? Убедитесь, что работы по обновлению или обслуживанию завершены.' }
    }
    $details = $Request.Description + [Environment]::NewLine + $Request.Root
    if ($Request.Action -eq 'Initialize' -and $Request.Group) {
        $details += [Environment]::NewLine + 'Группа: ' + $Request.Group
    }
    $message = $details + [Environment]::NewLine + [Environment]::NewLine + $question
    return [System.Windows.Forms.MessageBox]::Show($form, $message, 'Подтверждение',
        [System.Windows.Forms.MessageBoxButtons]::YesNo, [System.Windows.Forms.MessageBoxIcon]::Warning,
        [System.Windows.Forms.MessageBoxDefaultButton]::Button2) -eq [System.Windows.Forms.DialogResult]::Yes
}

# Передаём значения как Base64, включая апострофы, кавычки, пробелы, кириллицу и UNC.
function Encode-Argument([string]$Text) {
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($Text))
    return "([Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('$encoded')))"
}
function Start-Operation($Request) {
    if ($state.Busy) { return }
    $state.Busy = $true
    $state.Request = $Request
    Set-Unknown
    $status.Text = 'Состояние: выполняется операция…'
    Write-Journal ("[{0:HH:mm:ss}] {1}: {2} — {3}" -f (Get-Date), $Request.Action, $Request.Description, $Request.Root)
    $process = $null
    try {
        $command = '$ErrorActionPreference = ''Stop''; [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); try { ' +
            '& ' + (Encode-Argument $backend) + ' -Scope ' + (Encode-Argument $Request.Scope) +
            ' -Action ' + (Encode-Argument $Request.Action) + ' -Root ' + (Encode-Argument $Request.Root)
        if ($Request.Action -eq 'Initialize' -and $Request.Group) {
            $command += ' -AdministratorGroup ' + (Encode-Argument $Request.Group)
        }
        $command += '; exit $LASTEXITCODE } catch { [Console]::Error.WriteLine($_.Exception.ToString()); exit 1 }'
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
        $info = New-Object System.Diagnostics.ProcessStartInfo
        $info.FileName = $powerShell
        $info.Arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -OutputFormat Text -EncodedCommand ' + $encoded
        $info.UseShellExecute = $false
        $info.CreateNoWindow = $true
        $info.WorkingDirectory = [IO.Path]::GetTempPath()
        $info.RedirectStandardOutput = $true
        $info.RedirectStandardError = $true
        $info.StandardOutputEncoding = [Text.Encoding]::UTF8
        $info.StandardErrorEncoding = [Text.Encoding]::UTF8
        $process = [System.Diagnostics.Process]::Start($info)
        if ($null -eq $process) { throw 'Не удалось запустить административный процесс.' }
        $state.Process = $process
        $state.Output = $process.StandardOutput.ReadToEndAsync()
        $state.Errors = $process.StandardError.ReadToEndAsync()
        $timer.Start()
    } catch {
        if ($null -ne $process) { $process.Dispose() }
        $state.Process = $null; $state.Output = $null; $state.Errors = $null; $state.Request = $null
        $state.Busy = $false
        Set-Unknown
        Write-Journal $_.Exception.ToString()
        Show-Error "Не удалось получить результат операции. Проверьте состояние метки повторно.`r`n$($_.Exception.Message)"
    }
}
function Invoke-Action([string]$Action) {
    if ($state.Busy) { return }
    try {
        $request = Get-Request $Action
        if ($Action -in @('Enable','Disable')) {
            if ($null -eq $state.Verified -or $state.Verified.Scope -ne $request.Scope -or
                $state.Verified.Root -ne $request.Root) {
                Set-Unknown
                throw 'Сначала проверьте состояние выбранного каталога.'
            }
        }
        if ($Action -ne 'Status' -and -not (Confirm-Action $request)) { return }
        Start-Operation $request
    } catch { Show-Error $_.Exception.Message }
}

# Код возврата обязателен; состояние отображается только после успешного ответа Status.
# Чтение обоих потоков идёт асинхронно, чтобы сетевые задержки не блокировали окно.
function Complete-Operation {
    $process = $state.Process
    if ($null -eq $process) { return }
    $next = $null
    try {
        if (-not $process.HasExited -or -not $state.Output.IsCompleted -or -not $state.Errors.IsCompleted) { return }
    } catch { 
        Write-Journal $_.Exception.ToString()
        $timer.Stop()
        $process.Dispose()
        $state.Process = $null; $state.Output = $null; $state.Errors = $null; $state.Request = $null; $state.Busy = $false
        Set-Unknown
        Show-Error 'Результат операции не определён. Проверьте состояние метки повторно.'
        return
    }
    $timer.Stop()
    $request = $state.Request
    try {
        $output = $state.Output.Result
        $errors = $state.Errors.Result
        Write-Journal $output
        Write-Journal $errors
        if ($process.ExitCode -ne 0) { throw "Административная команда завершилась с кодом $($process.ExitCode). Подробности в журнале." }
        if ($request.Action -eq 'Status') {
            $pattern = '(?m)^' + [regex]::Escape($request.Scope) + '[ \t]*:[ \t]*(ВКЛЮЧЕНО|ВЫКЛЮЧЕНО)[ \t]*\r?$'
            $match = [regex]::Match($output, $pattern)
            if (-not $match.Success) { throw 'Не удалось распознать состояние метки в ответе административной команды.' }
            $state.Verified = $request
            $state.MarkerEnabled = $match.Groups[1].Value -eq 'ВКЛЮЧЕНО'
            if ($state.MarkerEnabled) {
                $status.Text = 'Состояние: ОБСЛУЖИВАНИЕ ВКЛЮЧЕНО'
                $status.ForeColor = [System.Drawing.Color]::DarkRed
            } else {
                $status.Text = 'Состояние: обычная работа (метки нет)'
                $status.ForeColor = [System.Drawing.Color]::DarkGreen
            }
        } else {
            $next = @{ Action = 'Status'; Scope = $request.Scope; Root = $request.Root; Description = $request.Description; Group = '' }
        }
    } catch {
        Set-Unknown
        Write-Journal $_.Exception.ToString()
        Show-Error "Состояние не подтверждено. Проверьте адрес, доступ и журнал.`r`n$($_.Exception.Message)"
    } finally {
        $process.Dispose()
        $state.Process = $null; $state.Output = $null; $state.Errors = $null; $state.Request = $null
        $state.Busy = $false
        Update-Controls
    }
    if ($null -ne $next) { Start-Operation $next }
}

function Update-Scope {
    $pathHint.Text = if ($scope.SelectedIndex -eq 0) {
        'Выберите папку, в которой находится time schedule.exe.'
    } else {
        'Выберите папку проекта, рядом с Tasks.compact, а не сам Tasks.compact.'
    }
    Set-Unknown
}
$scope.Add_SelectedIndexChanged({ Update-Scope })
$root.Add_TextChanged({ Set-Unknown })
$browse.Add_Click({
    try {
        if (-not ('TimeScheduleAdmin.MaintenanceFolderDialog' -as [type])) {
            Add-Type -Path $folderPickerSource
        }
        $warning = $null
        $selected = [TimeScheduleAdmin.MaintenanceFolderDialog]::Select(
            $form.Handle, $pathHint.Text, $root.Text, [ref]$warning)
        if ($warning) { Write-Journal $warning }
        if ($null -ne $selected) { $root.Text = $selected }
    } catch {
        Write-Journal $_.Exception.ToString()
        Show-Error "Не удалось открыть окно выбора папки. Путь можно указать вручную.`r`n$($_.Exception.Message)"
    }
})
$check.Add_Click({ Invoke-Action 'Status' })
$initialize.Add_Click({ Invoke-Action 'Initialize' })
$enable.Add_Click({ Invoke-Action 'Enable' })
$disable.Add_Click({ Invoke-Action 'Disable' })
$timer.Add_Tick({ Complete-Operation })
$form.Add_FormClosing({
    param($sender, $e)
    if ($state.Busy) {
        $e.Cancel = $true
        $status.Text = 'Состояние: дождитесь окончания административной операции…'
    }
})
try {
    if (-not [IO.File]::Exists($backend)) { throw "Не найден соседний файл TimeScheduleMaintenance.ps1: $backend" }
    Update-Scope
    [void]$form.ShowDialog()
} catch {
    Show-Error $_.Exception.Message
    exit 1
} finally {
    $timer.Dispose()
    $form.Dispose()
    if ($null -ne $state.Process) { $state.Process.Dispose() }
}
