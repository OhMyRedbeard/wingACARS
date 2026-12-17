<#
Publishes a WingACARS release: checks, version bump, commit, tag and push.
GitHub then builds and publishes the download by itself (see .github/workflows/release.yml).

  release.bat 0.3.0            publish version 0.3.0
  release.bat 0.3.0 -SkipBuild skip the local test build
  release.bat -Undo 0.3.0      delete a bad tag (and its GitHub release if the gh tool is installed)
#>
param([string]$Version, [switch]$SkipBuild, [switch]$Yes, [string]$Undo)

Set-Location (Split-Path $PSScriptRoot -Parent)
$proj = 'src/Acars/Acars.csproj'

function Invoke-Git { & git.exe @args; if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed." } }
function Ask($q) { if (-not $Yes -and (Read-Host "$q [y/N]") -notmatch '^[yY]') { throw 'Cancelled. Nothing was pushed.' } }

try {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git is not installed (winget install Git.Git).' }
    & git rev-parse --is-inside-work-tree 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'This folder is not a Git repository (no .git folder). Run release.bat from your original WingACARS folder, or from a fresh clone of the GitHub repository.' }

    if ($Undo) {
        $tag = 'v' + $Undo.TrimStart('v')
        Ask "Delete tag $tag locally and on GitHub?"
        & git tag -d $tag
        & git push origin ":refs/tags/$tag"
        if (Get-Command gh -ErrorAction SilentlyContinue) { & gh release delete $tag --yes }
        else { Write-Host 'Delete the release on the GitHub Releases page by hand.' }
        return
    }

    $projXml = [IO.File]::ReadAllText((Resolve-Path $proj))
    $cur = if ($projXml -match '<Version>([^<]+)</Version>') { $Matches[1] } else { '?' }
    $lastTag = (& git describe --tags --abbrev=0 2>$null)
    Write-Host "Project version: $cur. Last release: $(if ($lastTag) { $lastTag } else { 'none yet' })."
    if (-not $Version) { $Version = Read-Host 'Version to release' }
    $Version = $Version.TrimStart('v')
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3, not '$Version'." }
    $tag = "v$Version"

    $branch = (& git rev-parse --abbrev-ref HEAD).Trim()
    if ($branch -ne 'main') { throw "You are on '$branch'. Switch to main first." }
    Invoke-Git fetch origin --tags --quiet
    if (& git tag -l $tag) { throw "Tag $tag already exists. Use -Undo $Version to remove it first." }
    if ([int](& git rev-list --count HEAD..origin/main) -gt 0) { throw 'GitHub has newer commits. Run: git pull' }

    if (-not (Select-String -Path CHANGELOG.md -Pattern ('^## ' + [regex]::Escape($Version) + '\b') -Quiet)) {
        # No notes written yet: draft them from the commit messages since the last release
        $range = if ($lastTag) { "$lastTag..HEAD" } else { 'HEAD' }
        $items = @(& git log $range --no-merges --pretty='- %s') | Where-Object { $_ -and $_ -notmatch '^- (Release v|Initial commit)' }
        if (-not $items) { $items = @('- Maintenance release.') }
        Write-Host "`nCHANGELOG.md has no section for $Version. Draft release notes:`n" -ForegroundColor Yellow
        $items | ForEach-Object { Write-Host "  $_" }
        Ask "`nAdd this to CHANGELOG.md and use it as the release notes? (n = stop so you can write your own)"
        $lines = [System.Collections.Generic.List[string]](Get-Content CHANGELOG.md)
        $at = $lines.FindIndex({ param($l) $l -match '^## ' })
        if ($at -lt 0) { $at = $lines.Count }
        $lines.InsertRange($at, [string[]](@("## $Version") + $items + @('')))
        [IO.File]::WriteAllLines((Resolve-Path CHANGELOG.md), $lines, (New-Object Text.UTF8Encoding $false))
    }
    $xml = [IO.File]::ReadAllText((Resolve-Path $proj))
    if ($xml -notmatch '<Version>([^<]+)</Version>') { throw "No <Version> found in $proj." }
    $old = $Matches[1]
    if ([version]$Version -lt [version]$old) { throw "Version $Version is older than the current $old." }
    if (Select-String -Path src/Acars/AppInfo.cs -Pattern 'Repo = "";' -Quiet) {
        Write-Host 'Note: AppInfo.Repo is empty, so the in-app update notice is off.' -ForegroundColor Yellow
    }

    if (-not $SkipBuild) {
        Write-Host 'Test build...'
        & dotnet build $proj -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw 'Build failed. Nothing was changed.' }
    }

    & git status --short
    Ask "Release $tag (version $old -> $Version) and push to $((& git remote get-url origin).Trim())?"

    if ($old -ne $Version) {
        $new = [regex]::Replace($xml, '<Version>[^<]+</Version>', "<Version>$Version</Version>")
        [IO.File]::WriteAllText((Resolve-Path $proj), $new, (New-Object Text.UTF8Encoding $false))
    }
    Invoke-Git add -A
    & git diff --cached --quiet
    if ($LASTEXITCODE -ne 0) { Invoke-Git commit -m "Release $tag" }
    Invoke-Git tag $tag
    Invoke-Git push origin main
    Invoke-Git push origin $tag

    $web = (& git remote get-url origin).Trim() -replace '\.git$', '' -replace '^git@github\.com:', 'https://github.com/'
    Write-Host "`nPushed $tag. GitHub is building it now." -ForegroundColor Green
    Write-Host "Progress: $web/actions"
    Write-Host "Download: $web/releases"
}
catch { Write-Host "`n$($_.Exception.Message)" -ForegroundColor Red; exit 1 }
