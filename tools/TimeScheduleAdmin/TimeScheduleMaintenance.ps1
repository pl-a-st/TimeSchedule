#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('Installation','Storage')]
    [string]$Scope,

    [Parameter(Mandatory=$true)]
    [ValidateSet('Initialize','Enable','Disable','Status')]
    [string]$Action,

    [Parameter(Mandatory=$true)]
    [string]$Root,

    # При необходимости укажите группу администраторов хранилища, имеющую право управления метками.
    [string]$AdministratorGroup
)
$ErrorActionPreference = 'Stop'
try {
    $rootPath = [IO.Path]::GetFullPath($Root)
    # GetAttributes на корне UNC-share может отказать даже для доступного ресурса.
    $entries = [IO.Directory]::EnumerateFileSystemEntries($rootPath).GetEnumerator()
    try { [void]$entries.MoveNext() } finally { $entries.Dispose() }
    $statePath = [IO.Path]::Combine($rootPath, 'TimeSchedule.Maintenance')
    $markerName = if ($Scope -eq 'Installation') { 'installation.flag' } else { 'storage.flag' }
    $marker = [IO.Path]::Combine($statePath, $markerName)
    if ($Action -eq 'Initialize') {
        # Не меняем ACL корневого каталога рабочих данных автоматически.
        if (-not [IO.Directory]::Exists($statePath)) {
            [void][IO.Directory]::CreateDirectory($statePath)
        }
        $acl = New-Object System.Security.AccessControl.DirectorySecurity
        $acl.SetAccessRuleProtection($true, $false)
        $inheritance = [Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
        $propagation = [Security.AccessControl.PropagationFlags]::None
        $allow = [Security.AccessControl.AccessControlType]::Allow
        $admins = [System.Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
        $system = [System.Security.Principal.SecurityIdentifier]::new('S-1-5-18')
        $users = [System.Security.Principal.SecurityIdentifier]::new('S-1-5-11')
        $current = [Security.Principal.WindowsIdentity]::GetCurrent().User
        foreach ($identity in @($admins, $system, $current)) {
            $rule = [System.Security.AccessControl.FileSystemAccessRule]::new($identity, [System.Security.AccessControl.FileSystemRights]::FullControl, $inheritance, $propagation, $allow)
            $acl.AddAccessRule($rule)
        }
        if ($AdministratorGroup) {
            $group = [System.Security.Principal.NTAccount]::new($AdministratorGroup)
            $rule = [System.Security.AccessControl.FileSystemAccessRule]::new($group, [System.Security.AccessControl.FileSystemRights]::FullControl, $inheritance, $propagation, $allow)
            $acl.AddAccessRule($rule)
        }
        $rule = [System.Security.AccessControl.FileSystemAccessRule]::new($users, [System.Security.AccessControl.FileSystemRights]::ReadAndExecute, $inheritance, $propagation, $allow)
        $acl.AddAccessRule($rule)
        [IO.Directory]::SetAccessControl($statePath, $acl)
        Write-Host "Каталог состояния подготовлен: $statePath"
        Write-Host 'Проверьте ACL родительской папки: обычные пользователи не должны иметь DeleteChild для этого каталога.'
        exit 0
    }
    # Не создаём управляющий каталог неявно и не считаем ошибку доступа выключенным обслуживанием.
    $attributes = [IO.File]::GetAttributes($statePath)
    if (-not ($attributes -band [IO.FileAttributes]::Directory)) {
        throw 'Управляющий каталог отсутствует. Выполните Initialize.'
    }
    $enabled = $false
    try { [void][IO.File]::GetAttributes($marker); $enabled = $true }
    catch [IO.FileNotFoundException] { [void][IO.File]::GetAttributes($statePath) }
    if ($Action -eq 'Enable' -and -not $enabled) {
        # Пустая постоянная метка; создание атомарно относительно её существования.
        $stream = [IO.File]::Open($marker,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
        try { $stream.Flush($true) } finally { $stream.Dispose() }
        $enabled = $true
    }
    if ($Action -eq 'Disable' -and $enabled) {
        [IO.File]::Delete($marker)
        $enabled = $false
    }
    $label = if ($enabled) { 'ВКЛЮЧЕНО' } else { 'ВЫКЛЮЧЕНО' }
    Write-Host "$Scope : $label"
    Write-Host $marker
    exit 0
}
catch {
    Write-Error ("Не удалось выполнить управление обслуживанием: " + $_.Exception.Message) -ErrorAction Continue
    exit 1
}
