<#
One-time setup: connects this folder to a GitHub repository and pushes the code.

  setup-repo.bat OhMyRedbeard/wingACARS       use a repository you already created (must be empty)
  setup-repo.bat wing-acars [-Public]         create a new repository under your account (needs the GitHub CLI)

Needs Git (winget install Git.Git). Pushing opens a browser sign-in the first time.
#>
param([Parameter(Mandatory = $true)][string]$Repo, [switch]$Public)

Set-Location (Split-Path $PSScriptRoot -Parent)
try {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git is not installed (winget install Git.Git).' }
    if (-not (& git config user.name) -or -not (& git config user.email)) {
        throw 'Set your Git identity first: git config --global user.name "Name" and git config --global user.email "you@example.com"'
    }

    $create = $Repo -notmatch '^[^/\s]+/[^/\s]+$'
    if ($create) {
        if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Creating a repository needs the GitHub CLI: winget install GitHub.cli, then gh auth login' }
        & gh auth status 2>$null
        if ($LASTEXITCODE -ne 0) { throw 'Not signed in to GitHub. Run: gh auth login' }
        $slug = (& gh api user --jq .login).Trim() + "/$Repo"
    } else { $slug = $Repo }

    $file = 'src/Acars/AppInfo.cs'
    $text = [IO.File]::ReadAllText((Resolve-Path $file))
    $text = $text -replace 'Repo = "[^"]*";', "Repo = `"$slug`";"
    [IO.File]::WriteAllText((Resolve-Path $file), $text, (New-Object Text.UTF8Encoding $false))

    if (-not (Test-Path .git)) { & git init -b main | Out-Null }
    & git add -A
    & git commit -m 'Initial commit'

    if ($create) {
        $vis = if ($Public) { '--public' } else { '--private' }
        & gh repo create $slug $vis --source . --remote origin --push
        if ($LASTEXITCODE -ne 0) { throw 'Could not create the repository.' }
    } else {
        $url = "https://github.com/$slug.git"
        if ((& git remote) -contains 'origin') { & git remote set-url origin $url } else { & git remote add origin $url }
        $heads = & git ls-remote --heads origin
        if ($LASTEXITCODE -ne 0) { throw "Cannot reach $url. Check the name and that you are signed in to the right GitHub account." }
        if ($heads) { throw "$slug already has commits. Empty it (or tell Claude what is in it) before pushing." }
        & git push -u origin main
        if ($LASTEXITCODE -ne 0) { throw 'Push failed.' }
    }

    Write-Host "`nDone: https://github.com/$slug" -ForegroundColor Green
    Write-Host 'Check the Actions tab for a green build, then run release.bat x.y.z to publish.'
}
catch { Write-Host "`n$($_.Exception.Message)" -ForegroundColor Red; exit 1 }
