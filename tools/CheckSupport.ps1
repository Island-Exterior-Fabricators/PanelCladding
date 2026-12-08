function Get-CheckMode {
    param(
        [switch] $Full,
        [string] $HubVerifies
    )
    if ($Full -or $HubVerifies -ne '1') { return 'Full' }
    return 'Quick'
}

function Get-QuickSmokeNames {
    param(
        [string[]] $ChangedPaths,
        [string[]] $AllSmokes
    )
    $paths = @($ChangedPaths | ForEach-Object { $_ -replace '\\', '/' })
    $sharedChange = @($paths | Where-Object {
        $_ -like 'src/*' -or $_ -like 'tests/Shared/*' -or $_ -like 'tests/Smoke/Directory.Build.props' -or
        $_ -like 'tests/Directory.Build.props' -or $_ -eq 'Directory.Build.props' -or $_ -eq 'global.json' -or $_ -eq 'tests/Run-Regression.ps1'
    }).Count -gt 0
    if ($sharedChange) { return @($AllSmokes) }
    @($AllSmokes | Where-Object {
        $prefix = "tests/Smoke/$_/"
        @($paths | Where-Object { $_.StartsWith($prefix) }).Count -gt 0
    })
}

function Invoke-RepositoryGit {
    param(
        [string] $Repo,
        [string[]] $Arguments
    )
    $saved = $env:GIT_CONFIG_PARAMETERS
    try {
        Remove-Item Env:GIT_CONFIG_PARAMETERS -ErrorAction SilentlyContinue
        $global:LASTEXITCODE = 0
        & git -C $Repo @Arguments 2>$null
    }
    finally {
        if ($null -ne $saved) { $env:GIT_CONFIG_PARAMETERS = $saved }
    }
}

function Get-CheckRecordPath {
    param([string] $Repo)
    $common = @(Invoke-RepositoryGit $Repo @('rev-parse', '--path-format=absolute', '--git-common-dir'))
    if ($LASTEXITCODE -ne 0 -or $common.Count -eq 0 -or -not $common[0]) { return $null }
    Join-Path ([string] $common[0]) 'check-passed'
}

function Write-CheckRecord {
    param(
        [string] $Repo,
        [string] $Mode,
        [int] $Keep = 20
    )
    if ($Mode -ne 'Full') { return $false }
    $recordPath = Get-CheckRecordPath $Repo
    if (-not $recordPath) { return $false }
    $dirty = @(Invoke-RepositoryGit $Repo @('status', '--porcelain'))
    if ($LASTEXITCODE -ne 0 -or $dirty.Count -gt 0) { return $false }
    $tree = @(Invoke-RepositoryGit $Repo @('rev-parse', 'HEAD^{tree}'))
    if ($LASTEXITCODE -ne 0 -or $tree.Count -eq 0) { return $false }
    $known = @()
    if (Test-Path -LiteralPath $recordPath -PathType Leaf) {
        $known = @(Get-Content -LiteralPath $recordPath | Where-Object { $_ -and $_ -ne $tree[0] })
    }
    $lines = @($known + [string] $tree[0]) | Select-Object -Last $Keep
    try {
        [System.IO.File]::WriteAllText($recordPath, (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding $false))
    }
    catch {
        return $false
    }
    return $true
}

function Enable-RepositoryHooks {
    param([string] $Repo)
    $inside = @(Invoke-RepositoryGit $Repo @('rev-parse', '--is-inside-work-tree'))
    if ($LASTEXITCODE -ne 0 -or $inside.Count -eq 0 -or $inside[0] -ne 'true') { return $null }
    Invoke-RepositoryGit $Repo @('symbolic-ref', '-q', 'HEAD') | Out-Null
    if ($LASTEXITCODE -ne 0) { return $null }
    $installer = Join-Path $Repo 'tools\install-hooks.ps1'
    if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) { return $null }
    $hooksPath = @(Invoke-RepositoryGit $Repo @('config', '--get', 'core.hooksPath'))
    if ($hooksPath.Count -gt 0 -and $hooksPath[0]) {
        $resolved = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($Repo, [string] $hooksPath[0])).TrimEnd('\', '/')
        $own = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($Repo, '.githooks')).TrimEnd('\', '/')
        if ($resolved -eq $own) { return $null }
        return "core.hooksPath is '$($hooksPath[0])', so the repository hooks are not active here; to add them, call .githooks/pre-push, pre-commit and commit-msg from the hooks in that folder."
    }
    try {
        & $installer | Out-Null
        $after = @(Invoke-RepositoryGit $Repo @('config', '--get', 'core.hooksPath'))
        if ($after.Count -eq 0 -or -not $after[0]) { return 'Could not activate the repository hooks (core.hooksPath is not writable); run tools/install-hooks.ps1 when it is.' }
        return "Activated the repository hooks (core.hooksPath = .githooks) in this clone; run tools/install-hooks.ps1 to confirm."
    }
    catch {
        return "Could not activate the repository hooks ($($_.Exception.Message)); run tools/install-hooks.ps1 when it is possible."
    }
}
