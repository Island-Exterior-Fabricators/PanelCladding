[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $repo 'tools\CheckSupport.ps1')
Remove-Item Env:GIT_CONFIG_PARAMETERS -ErrorAction SilentlyContinue

function Assert-Equal($Actual, $Expected, [string] $What) {
    if ((@($Actual) -join '|') -ne (@($Expected) -join '|')) {
        throw "$What : expected '$(@($Expected) -join '|')' but got '$(@($Actual) -join '|')'."
    }
}

function Invoke-TestGit([string] $Folder, [string[]] $Arguments) {
    $global:LASTEXITCODE = 0
    $output = & git -C $Folder @Arguments
    if ($LASTEXITCODE -ne 0) { throw "git $($Arguments -join ' ') failed in $Folder." }
    $output
}

function New-TestClone([string] $Folder) {
    New-Item -ItemType Directory -Force -Path (Join-Path $Folder 'tools') | Out-Null
    Invoke-TestGit $Folder @('init', '-q', '-b', 'main') | Out-Null
    Invoke-TestGit $Folder @('config', 'user.name', 'Check Mode Test') | Out-Null
    Invoke-TestGit $Folder @('config', 'user.email', 'check-mode@example.invalid') | Out-Null
    Invoke-TestGit $Folder @('config', 'commit.gpgsign', 'false') | Out-Null
    Invoke-TestGit $Folder @('config', 'core.autocrlf', 'false') | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo 'tools\install-hooks.ps1') -Destination (Join-Path $Folder 'tools')
    Set-Content -LiteralPath (Join-Path $Folder 'a.txt') -Value 'one'
    Invoke-TestGit $Folder @('add', '-A') | Out-Null
    Invoke-TestGit $Folder @('commit', '-q', '-m', 'first') | Out-Null
}

Assert-Equal (Get-CheckMode -HubVerifies '') 'Full' 'variable unset'
Assert-Equal (Get-CheckMode -HubVerifies $null) 'Full' 'variable null'
Assert-Equal (Get-CheckMode -HubVerifies '0') 'Full' 'variable 0'
Assert-Equal (Get-CheckMode -HubVerifies '1') 'Quick' 'variable 1'
Assert-Equal (Get-CheckMode -Full -HubVerifies '1') 'Full' 'variable 1 with -Full'
Assert-Equal (Get-CheckMode -Full -HubVerifies '') 'Full' '-Full alone'
Write-Output '[OK] Mode choice: unset gives Full, SUPERAGENT2_HUB_VERIFIES=1 gives Quick, -Full gives Full.'

$all = @('alpha', 'beta', 'gamma')
Assert-Equal (Get-QuickSmokeNames -ChangedPaths @('docs/design.md', 'tools/check.ps1') -AllSmokes $all) @() 'documents and tools change no smoke'
Assert-Equal (Get-QuickSmokeNames -ChangedPaths @('tests/Smoke/beta/Program.cs') -AllSmokes $all) @('beta') 'one smoke changed'
Assert-Equal (Get-QuickSmokeNames -ChangedPaths @('src/PanelCladdingEditor/Domain/X.cs') -AllSmokes $all) $all 'plug-in code changed'
Assert-Equal (Get-QuickSmokeNames -ChangedPaths @('tests\Shared\RegressionPaths.cs') -AllSmokes $all) $all 'shared test code changed'
Write-Output '[OK] Quick mode runs the smokes of changed smoke projects, and all of them when the plug-in or shared code changed.'

$root = Join-Path $repo ('artifacts\tests\check-mode-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
try {
    $clean = Join-Path $root 'clean'
    New-TestClone $clean
    $recordPath = Get-CheckRecordPath $clean
    $tree = Invoke-TestGit $clean @('rev-parse', 'HEAD^{tree}')

    Assert-Equal (Write-CheckRecord -Repo $clean -Mode 'Quick') $false 'quick run records'
    if (Test-Path -LiteralPath $recordPath) { throw 'A quick-mode run wrote a record.' }

    Set-Content -LiteralPath (Join-Path $clean 'a.txt') -Value 'changed'
    Assert-Equal (Write-CheckRecord -Repo $clean -Mode 'Full') $false 'dirty tree records'
    if (Test-Path -LiteralPath $recordPath) { throw 'A run with uncommitted changes wrote a record.' }
    Invoke-TestGit $clean @('checkout', '--', 'a.txt') | Out-Null

    Assert-Equal (Write-CheckRecord -Repo $clean -Mode 'Full') $true 'clean full run records'
    Assert-Equal (Get-Content -LiteralPath $recordPath) $tree 'recorded tree'
    Write-CheckRecord -Repo $clean -Mode 'Full' | Out-Null
    Assert-Equal @(Get-Content -LiteralPath $recordPath).Count 1 'the same tree is recorded once'

    Set-Content -LiteralPath (Join-Path $clean 'a.txt') -Value 'two'
    Invoke-TestGit $clean @('commit', '-q', '-a', '-m', 'second') | Out-Null
    Write-CheckRecord -Repo $clean -Mode 'Full' | Out-Null
    Assert-Equal @(Get-Content -LiteralPath $recordPath).Count 2 'a new tree is added'
    Assert-Equal (Get-Content -LiteralPath $recordPath)[1] (Invoke-TestGit $clean @('rev-parse', 'HEAD^{tree}')) 'newest tree last'
    Write-Output '[OK] The check records the tree of HEAD only after a clean full run.'

    $fresh = Join-Path $root 'fresh'
    New-TestClone $fresh
    $message = Enable-RepositoryHooks $fresh
    if ($message -notlike 'Activated*') { throw "A fresh clone did not get the hooks activated: $message" }
    Assert-Equal (Invoke-TestGit $fresh @('config', '--get', 'core.hooksPath')) '.githooks' 'hooksPath after activation'
    Assert-Equal (Enable-RepositoryHooks $fresh) $null 'hooks already active'

    $elsewhere = Join-Path $root 'elsewhere'
    New-TestClone $elsewhere
    Invoke-TestGit $elsewhere @('config', 'core.hooksPath', 'other-hooks') | Out-Null
    $message = Enable-RepositoryHooks $elsewhere
    if ($message -notlike "core.hooksPath is 'other-hooks'*") { throw "A foreign core.hooksPath was not reported: $message" }
    Assert-Equal (Invoke-TestGit $elsewhere @('config', '--get', 'core.hooksPath')) 'other-hooks' 'foreign hooksPath untouched'

    $plain = Join-Path $root 'plain'
    New-Item -ItemType Directory -Force -Path $plain | Out-Null
    Assert-Equal (Enable-RepositoryHooks $plain) $null 'folder outside git'

    $detached = Join-Path $root 'detached'
    New-TestClone $detached
    Invoke-TestGit $detached @('checkout', '-q', '--detach') | Out-Null
    Assert-Equal (Enable-RepositoryHooks $detached) $null 'detached checkout'
    $global:LASTEXITCODE = 0
    $hooksPath = @(& git -C $detached config --get core.hooksPath)
    Assert-Equal $hooksPath @() 'detached checkout left alone'
    Write-Output '[OK] Hook activation: a fresh clone is activated; a foreign core.hooksPath, a plain folder and a detached checkout are left unchanged.'
}
finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
