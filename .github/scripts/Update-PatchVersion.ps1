<#
.SYNOPSIS
    Sets the patch part of VersionPrefix in Directory.Build.props to one more than the pull request's target release branch, so each merge into a
    release branch ships a new MM.mm.pp version.

.DESCRIPTION
    Nothing changes when the major or minor part differs from the target's, which is how a new release line is started by hand, or when the patch is
    already ahead of the target's, so running again after the bump changes nothing. Each part keeps the zero-padded width the target branch uses.
    The target branch must already be fetched as origin/<branch>.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $p_TargetBranch
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$propsFileName = 'Directory.Build.props'
$propsPath = Join-Path $PSScriptRoot "../../$propsFileName"
$versionPattern = '(?<=<VersionPrefix>)(?<major>\d+)\.(?<minor>\d+)\.(?<patch>\d+)(?=</VersionPrefix>)'

function Get-VersionMatch([string] $p_Content, [string] $p_Source)
{
    $match = [regex]::Match($p_Content, $versionPattern)
    if (-not $match.Success) { throw "No MM.mm.pp VersionPrefix found in $p_Source." }
    return $match
}

$content = [IO.File]::ReadAllText($propsPath)
$current = Get-VersionMatch $content $propsFileName
$target = Get-VersionMatch ((git show "origin/${p_TargetBranch}:$propsFileName") -join "`n") "origin/$p_TargetBranch"

if ([int]$current.Groups['major'].Value -ne [int]$target.Groups['major'].Value -or [int]$current.Groups['minor'].Value -ne [int]$target.Groups['minor'].Value) {
    Write-Host "Left $($current.Value) as is: it starts a release line other than $($target.Value) on $p_TargetBranch."
    return
}

if ([int]$current.Groups['patch'].Value -gt [int]$target.Groups['patch'].Value) {
    Write-Host "Left $($current.Value) as is: it is already ahead of $($target.Value) on $p_TargetBranch."
    return
}

$targetPatch = $target.Groups['patch'].Value
$patch = ([int]$targetPatch + 1).ToString("D$($targetPatch.Length)")
$version = "$($target.Groups['major'].Value).$($target.Groups['minor'].Value).$patch"

[IO.File]::WriteAllText($propsPath, $content.Remove($current.Index, $current.Length).Insert($current.Index, $version), [Text.UTF8Encoding]::new($false))
Write-Host "Set VersionPrefix from $($current.Value) to $version, one patch past $p_TargetBranch."
