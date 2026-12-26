$ErrorActionPreference='Stop'
$folder=Join-Path $PSScriptRoot 'app'
if (!(Test-Path "$folder\OviPods.exe")) { throw 'Publish OviPods to app first.' }
$link=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'OviPods.lnk'))
$link.TargetPath="$folder\OviPods.exe"
$link.WorkingDirectory=$folder
$link.Save()
$action=New-ScheduledTaskAction -Execute "$folder\OviPods.exe" -WorkingDirectory $folder
$principal=New-ScheduledTaskPrincipal -UserId "$env:COMPUTERNAME\$env:USERNAME" -LogonType Interactive -RunLevel Limited
$name='OviPods-Launch-'+[guid]::NewGuid()
Register-ScheduledTask -TaskName $name -Action $action -Principal $principal | Out-Null
try {
    Start-ScheduledTask $name
    Start-Sleep 4
    Get-Process OviPods | select Id,SessionId,Path
} finally { schtasks.exe /Delete /TN $name /F }
