<#
.SYNOPSIS
    Makes a release of Label Printer in releases\v<version>\: sets the version, moves the changelog's
    Unreleased notes under it, publishes the app, packs a setup program and update packages with Velopack,
    commits and tags, and publishes it all as a GitHub release that installed copies update from.

.DESCRIPTION
    The version, in order of what is given:
      -Version 1.4.0      exactly this version
      -Bump major|minor|patch
                          the project's version with that part raised (1.3.2 -> 2.0.0 / 1.4.0 / 1.3.3)
      (neither)           the project's version if it has not been released yet (it has no section in
                          CHANGELOG.md), otherwise the next patch version

    Steps: checks that the working tree is clean and CHANGELOG.md has notes under [Unreleased]; runs the
    tests; writes the version into LabelPrinter.csproj and gives the Unreleased notes a section of their own
    with today's date; publishes (Release, win-x64, self-contained) into releases\v<version>\app\ with the
    licences; fetches the last release from GitHub so Velopack (vpk, pinned in dotnet-tools.json) can make
    delta updates against it; packs LabelPrinter-win-Setup.exe, a portable zip, the full and delta packages
    and the update feed into releases\v<version>\; commits the version and changelog and tags v<version>;
    pushes the commit and the tag, and uploads the packages with vpk as the GitHub release of the tag, with
    the release notes as its text. Installed copies find the new version there.
    If publishing fails, the project file and changelog are put back. -NoPush stops after the local commit
    and tag (and says what to run later); -NoGit leaves Git and GitHub alone altogether.

    Before anything changes, the script checks that GitHub can be reached: the GitHub CLI (gh) is installed
    and signed in, and the branch is not behind its remote, so a release does not stop halfway on that.

    Old releases: release folders older than -KeepDays days (default 30) are deleted, but the newest
    release is always kept, however old.

.EXAMPLE
    .\tools\release.ps1                  # first release: 1.0.0, as the project file says
    .\tools\release.ps1 -Bump minor      # 1.0.0 -> 1.1.0
    .\tools\release.ps1 -Version 2.0.0 -SkipTests
    .\tools\release.ps1 -NoPush          # make and tag it here; push and publish later
#>
param(
    [string]$Version = "",
    [ValidateSet("", "major", "minor", "patch")][string]$Bump = "",
    [int]$KeepDays = 30,
    [switch]$SkipTests,
    [switch]$NoPush,
    [switch]$NoGit
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root "src\LabelPrinter\LabelPrinter.csproj"
$changelog = Join-Path $root "CHANGELOG.md"
$releases = Join-Path $root "releases"
$repoUrl = "https://github.com/brudvik/LabelPrinter"
$utf8 = New-Object System.Text.UTF8Encoding $false

function Invoke-Native([string]$What, [scriptblock]$Command) {
    # The exit code says whether it worked: git and gh write warnings and progress to their error output,
    # which Windows PowerShell would otherwise take as a stopping error.
    $ErrorActionPreference = "Continue"
    & $Command 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)." }
}

# Runs a command only to ask it something: its output and errors are dropped, its exit code returned.
# (Windows PowerShell turns a native command's error output into a stopping error under "Stop".)
function Get-ExitCode([scriptblock]$Command) {
    $ErrorActionPreference = "Continue"
    & $Command *> $null
    return $LASTEXITCODE
}

# --- Which version -----------------------------------------------------------------------------------
$projectText = [IO.File]::ReadAllText($project)
$match = [regex]::Match($projectText, "<Version>(\d+)\.(\d+)\.(\d+)</Version>")
if (-not $match.Success) { throw "No <Version>x.y.z</Version> in $project." }
$current = "$($match.Groups[1].Value).$($match.Groups[2].Value).$($match.Groups[3].Value)"
$log = [IO.File]::ReadAllText($changelog, [Text.Encoding]::UTF8).Replace("`r`n", "`n")

if ($Version) {
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "The version must be three numbers, e.g. 1.4.0 (got '$Version')." }
} else {
    $major = [int]$match.Groups[1].Value; $minor = [int]$match.Groups[2].Value; $patch = [int]$match.Groups[3].Value
    $released = $log.Contains("## [$current]")
    if (-not $Bump -and -not $released) { $Version = $current }
    else {
        switch ($(if ($Bump) { $Bump } else { "patch" })) {
            "major" { $Version = "$($major + 1).0.0" }
            "minor" { $Version = "$major.$($minor + 1).0" }
            "patch" { $Version = "$major.$minor.$($patch + 1)" }
        }
    }
}
$tag = "v$Version"
if ($log.Contains("## [$Version]")) { throw "CHANGELOG.md already has a section for $Version." }
"Releasing $Version (the project file says $current)."

# --- Checks before anything changes ------------------------------------------------------------------
$unreleased = [regex]::Match($log, "## \[Unreleased\]\n(?<notes>[\s\S]*?)(?=\n## \[|\n\[Unreleased\]:|$)")
if (-not $unreleased.Success) { throw "CHANGELOG.md has no '## [Unreleased]' section." }
$notes = $unreleased.Groups["notes"].Value.Trim()
if (-not $notes) { throw "CHANGELOG.md has nothing under [Unreleased]: write what changed first." }

if (-not $NoGit) {
    Push-Location $root
    try {
        if (git status --porcelain) { throw "The working tree has changes that are not committed: commit them first, so the release is made from them." }
        if (git tag --list $tag) { throw "The tag $tag exists already." }
        $branch = git branch --show-current
        if (-not $NoPush) {
            if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw "The GitHub CLI (gh) is not installed: install it, or use -NoPush." }
            if ((Get-ExitCode { gh auth status }) -ne 0) { throw "gh is not signed in to GitHub: run 'gh auth login', or use -NoPush." }
            if ((Get-ExitCode { gh repo view }) -ne 0) { throw "The remote 'origin' is not a GitHub repository gh can reach: use -NoPush." }
            if (-not $branch) { throw "No branch is checked out: release from a branch, or use -NoPush." }
            Invoke-Native "git fetch" { git fetch -q origin }
            $behind = & { $ErrorActionPreference = "Continue"; git rev-list --count "HEAD..origin/$branch" 2>$null }
            if ($LASTEXITCODE -eq 0 -and [int]$behind -gt 0) { throw "$branch is $behind commit(s) behind origin/${branch}: pull first, or use -NoPush." }
            if ((Get-ExitCode { gh release view $tag }) -eq 0) { throw "GitHub already has a release $tag." }
        }
    } finally { Pop-Location }
}
$outDir = Join-Path $releases $tag
if (Test-Path $outDir) { throw "$outDir exists already." }

if (-not $SkipTests) {
    # The tests build the debug app; a running copy of it would stop the build from replacing it.
    $running = Get-Process LabelPrinter -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($root, [StringComparison]::OrdinalIgnoreCase) }
    if ($running) { throw "Close Label Printer (run from this folder) first: the tests build it again. Or use -SkipTests." }
    "Running the tests ..."
    Invoke-Native "The tests" { dotnet test --solution (Join-Path $root "LabelPrinter.slnx") }
}

# --- Version and changelog ---------------------------------------------------------------------------
$originalProject = $projectText
$originalLog = [IO.File]::ReadAllText($changelog, [Text.Encoding]::UTF8)
$today = (Get-Date).ToString("yyyy-MM-dd")

$newProject = $projectText.Replace($match.Value, "<Version>$Version</Version>")
$newLog = $log.Replace("## [Unreleased]`n", "## [Unreleased]`n`n## [$Version] - $today`n")
# The links at the bottom: Unreleased compares from the new tag; the new version from the last one.
$previous = [regex]::Match($log, "\n## \[(\d+\.\d+\.\d+)\]")
$versionLink = if ($previous.Success) { "$repoUrl/compare/v$($previous.Groups[1].Value)...$tag" } else { "$repoUrl/releases/tag/$tag" }
$newLog = [regex]::Replace($newLog, "(?m)^\[Unreleased\]: .*$", "[Unreleased]: $repoUrl/compare/$tag...HEAD`n[$Version]: $versionLink")
$newLog = [regex]::Replace($newLog, "\n{3,}", "`n`n")

[IO.File]::WriteAllText($project, $newProject, $utf8)
[IO.File]::WriteAllText($changelog, $newLog.Replace("`n", "`r`n"), $utf8)

# --- Publish -----------------------------------------------------------------------------------------
try {
    "Publishing $tag ..."
    New-Item -ItemType Directory -Force $outDir | Out-Null
    $publishDir = Join-Path $outDir "app"
    Invoke-Native "Publishing" {
        dotnet publish (Split-Path $project) -nologo -v q -p:PublishProfile=win-x64 "-p:PublishDir=$publishDir\"
    }
    $notesFile = Join-Path $outDir "RELEASE-NOTES.md"
    $releaseNotes = "# Label Printer $Version`r`n`r`nReleased $today.`r`n`r`n" + $notes.Replace("`n", "`r`n") + "`r`n"
    [IO.File]::WriteAllText($notesFile, $releaseNotes, $utf8)

    # vpk, pinned in dotnet-tools.json to the same version as the Velopack package the app uses.
    Push-Location $root
    try {
        Invoke-Native "dotnet tool restore" { dotnet tool restore }
        # Delta packages are made against the last release's full package: fetch it from GitHub. Before the
        # first release made with Velopack there is none, and offline there is no way to get it: then only
        # the full package is made, which updates just as well, only larger.
        "Fetching the last release, for delta updates ..."
        $download = Get-ExitCode { dotnet vpk download github --repoUrl $repoUrl --outputDir $outDir }
        if ($download -ne 0) { Write-Warning "No earlier release could be fetched: this one is made without delta updates." }
        "Packing the setup program and the update packages ..."
        Invoke-Native "vpk pack" {
            dotnet vpk pack --packId LabelPrinter --packVersion $Version --packDir $publishDir --mainExe LabelPrinter.exe `
                --packTitle "Label Printer" --packAuthors "Kjell Arne Brudvik" --icon (Join-Path (Split-Path $project) "app.ico") `
                --releaseNotes $notesFile --outputDir $outDir
        }
    } finally { Pop-Location }
} catch {
    [IO.File]::WriteAllText($project, $originalProject, $utf8)
    [IO.File]::WriteAllText($changelog, $originalLog, $utf8)
    if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
    throw
}

# --- Commit and tag ----------------------------------------------------------------------------------
if (-not $NoGit) {
    Push-Location $root
    try {
        Invoke-Native "git add" { git add -- $project $changelog }
        Invoke-Native "git commit" { git commit -q -m "Release $Version" -m "Sets the version to $Version and moves the changelog's Unreleased notes under it." }
        Invoke-Native "git tag" { git tag -a $tag -m "Label Printer $Version" }
    } finally { Pop-Location }
}

# --- Push and make the GitHub release ----------------------------------------------------------------
$releaseNotesFile = Join-Path $outDir "RELEASE-NOTES.md"
# vpk uploads what it packed (setup, portable zip, packages, the update feed) as the release of the tag; gh
# then gives the release the changelog's notes as its text.
$uploadHint = "dotnet vpk upload github --repoUrl $repoUrl --token (gh auth token) --outputDir `"$outDir`" --tag $tag --releaseName `"Label Printer $Version`" --publish; gh release edit $tag --notes-file `"$releaseNotesFile`""
$published = $false
if (-not $NoGit -and -not $NoPush) {
    Push-Location $root
    try {
        "Pushing $branch and $tag ..."
        Invoke-Native "git push" { git push -q origin $branch }
        Invoke-Native "git push (tag)" { git push -q origin $tag }
        "Making the GitHub release ..."
        $token = & { $ErrorActionPreference = "Continue"; gh auth token 2>$null }
        if (-not $token) { throw "gh gave no token for GitHub." }
        Invoke-Native "vpk upload" {
            dotnet vpk upload github --repoUrl $repoUrl --token $token --outputDir $outDir --tag $tag --releaseName "Label Printer $Version" --publish
        }
        Invoke-Native "gh release edit" { gh release edit $tag --notes-file $releaseNotesFile }
        $published = $true
    } catch {
        # The release is made and tagged here; only GitHub is missing. Say how to finish by hand.
        Write-Warning "Publishing on GitHub stopped: $($_.Exception.Message)"
        Write-Warning "The release is committed and tagged here. To finish:"
        Write-Warning "  git push origin $branch; git push origin $tag"
            Write-Warning "  $uploadHint"
    } finally { Pop-Location }
}

# --- Old releases ------------------------------------------------------------------------------------
# Newest first by version; the newest stays whatever its age, the rest go after -KeepDays days.
$all = @(Get-ChildItem $releases -Directory | Where-Object { $_.Name -match '^v\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Name.Substring(1) } -Descending)
$cutoff = (Get-Date).AddDays(-$KeepDays)
foreach ($old in ($all | Select-Object -Skip 1)) {
    if ($old.CreationTime -lt $cutoff) {
        "Deleting $($old.Name) (made $($old.CreationTime.ToString('yyyy-MM-dd')), older than $KeepDays days)."
        Remove-Item -Recurse -Force $old.FullName
    }
}

""
"Released $Version in $outDir"
"  LabelPrinter-win-Setup.exe, LabelPrinter-win-Portable.zip, the update packages, RELEASE-NOTES.md"
if ($published) {
    "Published on GitHub: $repoUrl/releases/tag/$tag"
} elseif (-not $NoGit -and $NoPush) {
    "To publish it on GitHub:"
    "  git push origin HEAD; git push origin $tag"
    "  $uploadHint"
}
