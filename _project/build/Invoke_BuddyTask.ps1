#requires -Version 5.1
<#
.SYNOPSIS
Reports one synchronous task to AI Task Overlay. The default provider is custom.
.EXAMPLE
.\Invoke_BuddyTask.ps1 -Provider ollama -CommandName ollama -Arguments @('run','<installed-local-model>','Hello')
.EXAMPLE
.\Invoke_BuddyTask.ps1 -Task { Get-Date }
.NOTES
Use -CommandName for a native executable. In -Task, throw on failure of any
nested process. Only the provider, status and a random ID are passed to AI Task Overlay.
#>
[CmdletBinding(DefaultParameterSetName='Task', PositionalBinding=$false)]
param(
    [Parameter(ParameterSetName='Task')]
    [Parameter(ParameterSetName='Command')]
    [ValidateScript({ $_ -cmatch '\A[a-z][a-z0-9_-]{0,23}\z' })]
    [string]$Provider = 'custom',

    [Parameter(Mandatory, ParameterSetName='Command')]
    [ValidateNotNullOrEmpty()][string]$CommandName,
    [Parameter(ParameterSetName='Command')]
    [string[]]$Arguments = @(),

    [Parameter(Mandatory, ParameterSetName='Task')]
    [scriptblock]$Task,
    [Parameter(Mandatory, ParameterSetName='Test')]
    [switch]$SelfTest
)

function Send-BuddyTaskSignal {
    param([scriptblock]$Sender, [string]$Source, [string]$State, [string]$Key)
    try { $null = & $Sender '--ai-event' $Source $State $Key }
    catch {
        # Reporting failures must not abort the task or replace its error.
        Write-Warning -WarningAction Continue "AI Task Overlay could not receive the $State event."
    }
}

function Invoke-BuddyTrackedOperation {
    param([string]$Source, [scriptblock]$Sender, $Operation, [string[]]$Values = @(), [switch]$Native)
    $key = [guid]::NewGuid().ToString('N')
    $state = 'stop'
    try {
        Send-BuddyTaskSignal $Sender $Source 'start' $key
        if ($Native) {
            # Forward both native streams as-is. A progress line on stderr
            # need not indicate failure, so use the command's exit status.
            $PSNativeCommandUseErrorActionPreference = $false
            & $Operation @Values
            if (-not $? -or $LASTEXITCODE -ne 0) {
                throw "Task failed with native exit code $LASTEXITCODE."
            }
        } else {
            $ErrorActionPreference = 'Stop'
            & $Operation
        }
        $state = 'done'
    } finally {
        Send-BuddyTaskSignal $Sender $Source $state $key
    }
}

if ($PSCmdlet.ParameterSetName -eq 'Test') {
    # In-memory only. No executable resolution, helper launch, audio or network.
    $events = [System.Collections.Generic.List[object]]::new()
    $record = { $events.Add([string[]]$args) }
    $values = @('first value','x; $() & second')
    $answer = @(Invoke-BuddyTrackedOperation 'ollama' $record {
        Set-Variable -Name LASTEXITCODE -Value 0 -Scope 1
        $args
    } $values -Native)
    if ($answer.Count -ne 2 -or $answer[0] -cne $values[0] -or $answer[1] -cne $values[1]) {
        throw 'Argument or output mismatch.'
    }
    try {
        Invoke-BuddyTrackedOperation 'custom' $record { throw 'fixture' }
        throw 'Missing error.'
    } catch { if ($_.Exception.Message -cne 'fixture') { throw } }
    try {
        Invoke-BuddyTrackedOperation 'custom' $record { Set-Variable -Name LASTEXITCODE -Value 17 -Scope 1 } -Native
        throw 'Missing nonzero status.'
    } catch { if ($_.Exception.Message -cne 'Task failed with native exit code 17.') { throw } }
    $states = @('start','done','start','stop','start','stop')
    if ($events.Count -ne $states.Count) { throw 'Event count mismatch.' }
    $keys = @{}
    for ($i=0; $i -lt $events.Count; $i++) {
        $e = $events[$i]
        $expected = if ($i -lt 2) { 'ollama' } else { 'custom' }
        if ($e.Count -ne 4 -or $e[0] -cne '--ai-event' -or $e[1] -cne $expected -or
            $e[2] -cne $states[$i] -or $e[3] -cnotmatch '\A[0-9a-f]{32}\z') { throw 'Unexpected event payload.' }
        if ($i % 2 -eq 0) { $keys.Add($e[3],$true) }
        elseif ($e[3] -cne $events[$i-1][3]) { throw 'Task ID mismatch.' }
    }
    $unavailable = { throw 'unavailable receiver' }
    $result = Invoke-BuddyTrackedOperation 'custom' $unavailable { 'ok' } 3>$null
    if ($result -cne 'ok') { throw 'Receiver interrupted the operation.' }
    try {
        Invoke-BuddyTrackedOperation 'custom' $unavailable { throw 'original error' } 3>$null
        throw 'Missing task error.'
    } catch { if ($_.Exception.Message -cne 'original error') { throw } }
    'PASS: isolated tasks, arguments, output, failures, event metadata, unique IDs and offline receiver.'
    return
}

$notify = {
    $exe = Join-Path $PSScriptRoot 'Codex_Buddy.exe'
    if (-not [IO.File]::Exists($exe)) {
        $exe = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\Codex_Buddy\Codex_Buddy.exe'
    }
    if (-not [IO.File]::Exists($exe)) { throw 'Missing AI Task Overlay.' }
    # The sender may start a longer-lived overlay. Wait only for the sender.
    $process = Start-Process -FilePath $exe -ArgumentList $args -WindowStyle Hidden -PassThru -ErrorAction Stop
    try {
        if (-not $process.WaitForExit(6000)) { throw 'Sender timeout.' }
        if ($process.ExitCode -ne 0) { throw 'Event rejected.' }
    }
    finally { $process.Dispose() }
}

if ($PSCmdlet.ParameterSetName -eq 'Command') {
    $app = $ExecutionContext.InvokeCommand.GetCommand($CommandName,[System.Management.Automation.CommandTypes]::Application)
    if (-not $app -or [IO.Path]::GetExtension($app.Path) -ine '.exe') {
        throw 'Provide a Windows executable for -CommandName, or a script block for -Task.'
    }
    Invoke-BuddyTrackedOperation $Provider $notify $app $Arguments -Native
} else {
    Invoke-BuddyTrackedOperation $Provider $notify $Task
}
