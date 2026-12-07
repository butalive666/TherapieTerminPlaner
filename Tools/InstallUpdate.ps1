$ErrorActionPreference = 'Stop'
$reparsePoint = [IO.FileAttributes]::ReparsePoint
$target = [IO.Path]::GetFullPath($env:TTP_INSTALL_TARGET)
$folder = [IO.Path]::GetDirectoryName($target)
$stage = [IO.Path]::GetFullPath($env:TTP_INSTALL_STAGE)
$candidate = [IO.Path]::Combine($stage, 'update.exe')
$backup = $target + '.previous'
$lock = $null
$validStage = $false

try {
    if ([IO.Path]::GetDirectoryName($stage) -ine $folder -or
        [IO.Path]::GetFileName($stage) -cnotmatch '^\.ttp-update-[a-f0-9]{32}$' -or
        ([IO.File]::GetAttributes($stage) -band $reparsePoint) -or
        ([IO.File]::GetAttributes($candidate) -band $reparsePoint)) {
        throw 'Der vorbereitete Update-Ordner ist ungültig.'
    }
    $validStage = $true

    try { $parent = [Diagnostics.Process]::GetProcessById([int]$env:TTP_INSTALL_PARENT_ID) }
    catch [ArgumentException] { $parent = $null }
    if ($null -ne $parent) {
        try {
            if (-not $parent.HasExited -and $parent.StartTime.ToUniversalTime().Ticks -eq [long]$env:TTP_INSTALL_PARENT_STARTED -and
                -not $parent.WaitForExit(30000)) {
                throw 'Der TherapieTerminPlaner wurde nicht rechtzeitig geschlossen.'
            }
        }
        finally { $parent.Dispose() }
    }

    $lockPath = [IO.Path]::Combine($folder, '.ttp-install.lock')
    $lock = [IO.FileStream]::new($lockPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
    if (([IO.File]::GetAttributes($target) -band $reparsePoint) -or
        ([IO.File]::Exists($backup) -and ([IO.File]::GetAttributes($backup) -band $reparsePoint))) {
        throw 'Die Programmdatei oder ihre Sicherung ist eine Verknüpfung.'
    }
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($target)
    $currentVersion = [version]::new($info.FileMajorPart, $info.FileMinorPart, $info.FileBuildPart, $info.FilePrivatePart)
    if ($currentVersion -ne [version]$env:TTP_INSTALL_CURRENT_VERSION) {
        throw 'Die installierte Version hat sich inzwischen geändert.'
    }
    $hasher = [Security.Cryptography.SHA256]::Create()
    try {
        $download = [IO.File]::OpenRead($candidate)
        try {
            $digest = [BitConverter]::ToString($hasher.ComputeHash($download)).Replace('-', '')
        }
        finally { $download.Dispose() }
    }
    finally { $hasher.Dispose() }
    if ($digest -ine $env:TTP_INSTALL_DIGEST) {
        throw 'Die heruntergeladene Datei hat sich seit der Überprüfung geändert.'
    }

    [IO.File]::Replace($candidate, $target, $backup)
    try {
        $start = [Diagnostics.ProcessStartInfo]::new($target)
        $start.WorkingDirectory = $folder
        $start.UseShellExecute = $false
        $restarted = [Diagnostics.Process]::Start($start)
        if ($null -eq $restarted) { throw 'Der TherapieTerminPlaner konnte nicht neu gestartet werden.' }
        $restarted.Dispose()
    }
    catch {
        [IO.File]::Replace($backup, $target, [NullString]::Value)
        throw
    }
}
catch {
    [void][Reflection.Assembly]::Load('System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089')
    [void][Windows.Forms.MessageBox]::Show("Das Update konnte nicht installiert werden.`n`n$($_.Exception.Message)",
        'TherapieTerminPlaner - Update', 'OK', 'Error')
}
finally {
    if ($null -ne $lock) { $lock.Dispose() }
    if ($validStage) {
        try {
            [IO.File]::Delete($candidate)
            [IO.Directory]::Delete($stage)
        }
        catch [IO.IOException] { }
        catch [UnauthorizedAccessException] { }
    }
}
