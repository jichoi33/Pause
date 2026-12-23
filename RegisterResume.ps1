param(
    [string]$UserSid,
    [string]$AppDirectory,
    [switch]$Elevated
)
$ErrorActionPreference = 'Stop'
if (-not $UserSid) {
    $UserSid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
}
if (-not $AppDirectory) { $AppDirectory = Join-Path $env:LOCALAPPDATA 'Lock20' }
$taskName = 'Lock20-Resume-' + $UserSid
try {
    $exe = Join-Path $AppDirectory 'Pause.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'Pause.exe is missing.' }
    $action = New-ScheduledTaskAction -Execute $exe -Argument '--resume' -WorkingDirectory $AppDirectory
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $UserSid
    $principal = New-ScheduledTaskPrincipal -UserId $UserSid -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Hours 25)
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'Resume an existing Pause session at sign-in. Never start a new block.' -Force | Out-Null
    $verified = Get-ScheduledTask -TaskName $taskName
    if ($verified.State -eq 'Disabled') { throw 'The resume task is disabled.' }
    Set-Content -LiteralPath (Join-Path $AppDirectory 'task-name.txt') -Value $taskName -Encoding ASCII
    Write-Host 'Logon task registered successfully.'
    exit 0
}
catch {
    if (-not $Elevated) {
        Write-Host 'Task registration requires another attempt with administrator approval.'
        try {
            $arguments = '-NoLogo -NoProfile -ExecutionPolicy Bypass -File "{0}" -UserSid "{1}" -AppDirectory "{2}" -Elevated' -f $PSCommandPath, $UserSid, $AppDirectory
            $child = Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $arguments -Verb RunAs -Wait -PassThru
            exit $child.ExitCode
        }
        catch { Write-Host ('Registration failed: ' + $_.Exception.Message); exit 1 }
    }
    try { Set-Content -LiteralPath (Join-Path $AppDirectory 'setup-error.txt') -Value $_.Exception.ToString() -Encoding UTF8 } catch {}
    Write-Host 'Task registration failed. See setup-error.txt in the installation folder.'
    exit 1
}
