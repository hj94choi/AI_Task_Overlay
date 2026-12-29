# Explicit per-user deployment of a verified build. Never replace unrelated files.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$OverlayHash,
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$LinkHash
)
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..\.build\publish')).Path
$portable=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..\.build\portable')).Path
$programs=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs'
$dest=Join-Path $programs 'Codex_Buddy'
$startup=[Environment]::GetFolderPath('Startup')
$shortcut=Join-Path $startup 'Codex_Buddy_Link.lnk'
$expected=@{ 'Codex_Buddy.exe'=$OverlayHash; 'Codex_Buddy_Link.exe'=$LinkHash }
$origins=@{ 'Codex_Buddy.exe'=(Join-Path $portable 'Codex_Buddy.exe'); 'Codex_Buddy_Link.exe'=(Join-Path $source 'Codex_Buddy_Link.exe') }
foreach($folder in @($source,$portable,$programs,$startup)) {
    $item=Get-Item -LiteralPath $folder -Force
    if(-not $item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
       [IO.Path]::GetPathRoot($item.FullName) -ne [IO.Path]::GetPathRoot([Environment]::SystemDirectory)) {
        throw "Check local destination $folder"
    }
}
foreach($name in $expected.Keys) {
    $origin=$origins[$name]
    if((Get-FileHash -LiteralPath $origin).Hash -ne $expected[$name]) {throw "Unverified build $name"}
}
if((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath $shortcut)) {
    throw 'Existing deployment found. Inspect before replacing.'
}
$null=New-Item -ItemType Directory -Path $dest
foreach($name in $expected.Keys) {
    $target=Join-Path $dest $name
    [IO.File]::Copy($origins[$name],$target,$false)
    if((Get-FileHash -LiteralPath $target).Hash -ne $expected[$name]) {throw "Copy failed for $name"}
}
$exe=Join-Path $dest 'Codex_Buddy_Link.exe'
$shell=New-Object -ComObject WScript.Shell
$link=$shell.CreateShortcut($shortcut)
$link.TargetPath=$exe
$link.WorkingDirectory=$dest
$link.Description='AI Task Overlay - start and close the overlay with Codex Desktop'
$link.IconLocation="$exe,0"
$link.Save()
$read=$shell.CreateShortcut($shortcut)
if($read.TargetPath -ne $exe -or $read.WorkingDirectory -ne $dest -or $read.Arguments) {throw 'Shortcut mismatch'}
[pscustomobject]@{Shortcut=$shortcut;Target=$read.TargetPath;WorkingDirectory=$read.WorkingDirectory}
