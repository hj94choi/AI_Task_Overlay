# Audit Git objects, not just the current working directory. Read-only.
[CmdletBinding()]
param([switch]$Index)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot '..\..')
try {
    function Read-BuddyGit([string[]]$Arguments) {
        $result = git @Arguments
        if ($LASTEXITCODE -ne 0) { throw "git $($Arguments[0]) failed" }
        return $result
    }
    $allowed = '^(?:\.gitignore|\.gitattributes|(?:AGENTS|README|SECURITY)\.md|_project/(?:src/Program|(?:src|tests)/(?:[A-Za-z][A-Za-z0-9_]*/)+[A-Za-z][A-Za-z0-9_]*)\.cs|Codex_Buddy\.csproj|Build_(?:AI_Task_Overlay|Task_Pori|Codex_Buddy)\.cmd|LICENSE|(?:Desktop_Windows|Desktop_Interactions|Design_Reference)\.json|_project/build/(?:Check_Design|Package_Release|Test_Package)\.py|app\.manifest|NuGet\.Config|Browser/(?:manifest\.json|(?:detect|worker|status)\.js|status\.(?:css|html))|_project/browser/[A-Za-z]+\.test\.cjs|_project/build/[a-zA-Z0-9_]+\.(?:cmd|ps1)|_project/(?:link|setup)/[a-zA-Z0-9_]+\.(?:cpp|rc|h))$'
    $guide = '^(?:RELEASE|(?:AI|WEB)(?:\.(?:ko|ja))?|README\.(?:ko|ja))\.md$'
    # Only the reviewed public previews are binary. Keep previous reviewed blob IDs
    # when adding a replacement so older reachable commits remain auditable.
    $previewIds = @{
        'docs/assets/AI_Task_Overlay.gif' = @('7fdccf02745e6150f40f1fb568700df2a28e8935')
        'docs/assets/Presets.png' = @('2ac09a315ee403ff8eaee584ca0feaa7b83a98bc')
    }
    $reviewedIds = @($previewIds.Values | ForEach-Object { $_ })
    # Keep the patterns independent. Commas between concatenations make
    # PowerShell coerce the list into one long, ineffective expression.
    $deny = @(
        'github_pat_[a-zA-Z0-9_]{20,}'
        'gh[pousr]_[a-zA-Z0-9]{25,}'
        'sk-[a-zA-Z0-9_-]{24,}'
        'BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY'
        '[a-z]:[\\/]+Users[\\/]+(?!Public[\\/])'
        '[A-Za-z0-9+/]{1024}'
    )
    $objects = @{}
    function Test-BuddyTree([string[]]$Rows, [bool]$Historical = $false) {
        if (!$Rows.Count) { throw 'No entries to verify' }
        $oldSource = $Historical -and !($Rows -cmatch "\t_project/(?:src|tests)/")
        $oldGuides = $Historical -and !($Rows -cmatch "\tdocs/")
        $seen = @{}
        foreach ($row in $Rows) {
            if ($row -cnotmatch '^100644 (?:blob )?([a-f0-9]{40,64})(?: 0)?\t(.+)$') { throw 'Non-regular or unresolved entry' }
            $oid,$path = $Matches[1],$Matches[2]
            if ($seen[$path]) { throw "Colliding source path $path" }
            $seen[$path] = $true
            $preview = $path -cin $previewIds.Keys
            if ($preview -and $oid -cnotin $previewIds[$path]) { throw "Unreviewed preview in $path" }
            if (!$preview -and $oid -cin $reviewedIds) { throw "Misplaced binary in $path" }
            $source = $oldSource -and $path -cmatch '^[a-zA-Z][a-zA-Z0-9_]*\.cs$'
            $document = ($path -cmatch '^docs/(.+)$' -and $Matches[1] -cmatch $guide) -or ($oldGuides -and $path -cmatch $guide)
            if (!$preview -and !$source -and !$document -and $path -cnotmatch $allowed) { throw "Unexpected source path $path" }
            if ($objects[$oid]) { continue }
            $size = [int](Read-BuddyGit @('cat-file','-s',$oid))
            if ($preview) {
                if ($size -gt 2MB) { throw "Oversized preview $path" }
                $objects[$oid] = $true
                continue
            }
            if ($size -gt 524288) { throw "Oversized source $path" }
            $content = (Read-BuddyGit @('cat-file','blob',$oid)) -join [Environment]::NewLine
            if ($content.Contains([char]0)) { throw "Binary data in $path" }
            foreach($pattern in $deny) {
                if ($content -match $pattern) { throw "Inspect possible private data in $path" }
            }
            $objects[$oid] = $true
        }
    }
    if ($Index) {
        Test-BuddyTree @(Read-BuddyGit @('ls-files','--stage'))
        $scope = 'staged index'
    } else {
        $shallow = @(Read-BuddyGit @('rev-parse','--is-shallow-repository'))
        if ($shallow.Count -ne 1 -or $shallow[0] -cne 'false') {
            throw 'Full history unavailable. Use -Index for the staged check, or verify history in a complete clone.'
        }
        $commits = @(Read-BuddyGit @('rev-list','--all'))
        if (!$commits.Count) { throw 'No history. Use -Index before the first commit.' }
        # Only trees preceding the corresponding migration may have root sources or guides.
        $head = (Read-BuddyGit @('rev-parse','HEAD'))
        foreach($commit in $commits) {
            $rows = @(Read-BuddyGit @('ls-tree','-r',$commit))
            Test-BuddyTree $rows ($commit -cne $head)
        }
        $scope = "$($commits.Count) commits reachable from local refs"
    }
    Write-Output "PASS source path and private data patterns in $scope ($($objects.Count) unique blobs)"
} finally { Pop-Location }
