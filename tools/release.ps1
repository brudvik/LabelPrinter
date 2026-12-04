<#
.SYNOPSIS
    Makes a release of Label Printer in releases\v<version>\: sets the version, moves the changelog's
    Unreleased notes under it, publishes one self-contained LabelPrinter.exe, zips it, commits and tags.

.DESCRIPTION
    The version, in order of what is given:
      -Version 1.4.0      exactly this version
      -Bump major|minor|patch
                          the project's version with that part raised (1.3.2 -> 2.0.0 / 1.4.0 / 1.3.3)
      (neither)           the project's version if it has not been released yet (it has no section in
                          CHANGELOG.md), otherwise the next patch version

    Steps: checks that the working tree is clean and CHANGELOG.md has notes under [Unreleased]; runs the
    tests; writes the version into LabelPrinter.csproj and gives the Unreleased notes a section of their own
    with today's date; publishes (Release, win-x64, single file) into releases\v<version>\ with the licences
    and the release notes; zips them for uploading; commits the version and changelog and tags v<version>
    (local only: nothing is pushed). If publishing fails, the project file and changelog are put back.

    Old releases: release folders older than -KeepDays days (default 30) are deleted, but the newest
    release is always kept, however old.

.EXAMPLE
    .\tools\release.ps1                  # first release: 1.0.0, as the project file says
    .\tools\release.ps1 -Bump minor      # 1.0.0 -> 1.1.0
    .\tools\release.ps1 -Version 2.0.0 -SkipTests
#>
param(
    [string]$Version = "",
    [ValidateSet("", "major", "minor", "patch")][string]$Bump = "",
    [int]$KeepDays = 30,
    [switch]$SkipTests,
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
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)." }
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
    $publishDir = Join-Path $outDir "LabelPrinter-$Version"
    Invoke-Native "Publishing" {
        dotnet publish (Split-Path $project) -nologo -v q -p:PublishProfile=win-x64 "-p:PublishDir=$publishDir\"
    }
    $releaseNotes = "# Label Printer $Version`r`n`r`nReleased $today.`r`n`r`n" + $notes.Replace("`n", "`r`n") + "`r`n"
    [IO.File]::WriteAllText((Join-Path $publishDir "RELEASE-NOTES.md"), $releaseNotes, $utf8)
    [IO.File]::WriteAllText((Join-Path $outDir "RELEASE-NOTES.md"), $releaseNotes, $utf8)
    Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath (Join-Path $outDir "LabelPrinter-$Version-win-x64.zip")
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
"  LabelPrinter-$Version\LabelPrinter.exe, LabelPrinter-$Version-win-x64.zip, RELEASE-NOTES.md"
if (-not $NoGit) {
    "To publish it on GitHub:"
    "  git push --follow-tags"
    "  gh release create $tag `"$outDir\LabelPrinter-$Version-win-x64.zip`" --title `"Label Printer $Version`" --notes-file `"$outDir\RELEASE-NOTES.md`""
}
