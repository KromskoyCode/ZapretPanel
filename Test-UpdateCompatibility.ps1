param(
    [Parameter(Mandatory=$true)][string]$Previous,
    [Parameter(Mandatory=$true)][string]$Candidate
)
# Run once per release in a fresh Windows PowerShell process. Only load known release binaries.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem,PresentationFramework
$known = @{
    'E4A47D4B4E0E6AE5A0B79AF3BF920FCFB32DCFE245B701F51C624D805A7F1B04' = 'v2.1.0-beta.15'
    '9EEEDAFEC414C558103BFF77496A928168DFFE9641BB70424CC463DB7F432C36' = 'v2.1.0-beta.16'
}
$from = $known[(Get-FileHash -LiteralPath $Previous).Hash]
if (!$from) { throw 'Expected original beta 15 or 16 release ZIP' }
$name = Split-Path $Candidate -Leaf
if ($name -notmatch '^ZapretPanel-(v2\.1\.0-beta\.17)-Windows-x64\.zip$') { throw 'Unexpected release asset name' }
$tag = $Matches[1]
$temp = Join-Path ([IO.Path]::GetTempPath()) ('ZP-upgrade-' + [guid]::NewGuid())
$null = [IO.Directory]::CreateDirectory($temp)
$target = Join-Path $temp 'ZapretPanel.exe'
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Previous).Path)
try {
    $count = 0
    foreach ($line in Get-Content "$PSScriptRoot\ZapretPanel-src\components.sha256","$PSScriptRoot\ZapretPanel-src\profiles.sha256") {
        $path = $line.Substring(0,$line.Length-65).Replace('\','/')
        $stream = $zip.GetEntry("ZapretPanel/$path").Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne $line.Substring($line.Length-64)) { throw "Mismatch in $path" }
        } finally { $stream.Dispose() }
        $count++
    }
    if ($count -ne 90) { throw "Expected 90 files, got $count" }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('ZapretPanel/ZapretPanel.exe'),$target)
    # Isolate each assembly version and release the mapped EXE before cleanup.
    $localExe = Join-Path $PSScriptRoot 'ZapretPanel.exe'
    $candidatePath = (Resolve-Path -LiteralPath $Candidate).Path
    & powershell.exe -NoProfile -NonInteractive -Command {
        param($target,$candidatePath,$localExe,$tag)
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        Add-Type -AssemblyName System.IO.Compression.FileSystem,PresentationFramework
        $oldHash = (Get-FileHash -LiteralPath $target).Hash
        $type = [Reflection.Assembly]::LoadFrom("$target").GetType('PanelApp')
        $flags = [Reflection.BindingFlags]'Static,NonPublic'
        $asset = [Activator]::CreateInstance($type.GetNestedType('Asset'))
        $asset.name = Split-Path $candidatePath -Leaf
        $asset.digest = 'sha256:' + (Get-FileHash -LiteralPath $candidatePath).Hash
        $release = [Activator]::CreateInstance($type.GetNestedType('Release'))
        $release.tag_name = $tag
        $release.prerelease = $true
        $release.assets = @($asset)
        if (!$type.GetMethod('Package',$flags).Invoke($null,@($release))) { throw 'Package rejected' }
        $inputStream = [IO.File]::OpenRead("$candidatePath")
        try {
            $bytes = $type.GetMethod('ExtractPanel',$flags).Invoke($null,@($inputStream,$asset,"$tag"))
        } finally { $inputStream.Dispose() }
        $type.GetMethod('ReplacePanel',$flags).Invoke($null,@("$target",$bytes))
        if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $localExe).Hash -or
            (Get-FileHash -LiteralPath "$target.previous.bak").Hash -ne $oldHash) { throw 'Wrong EXE or backup' }
    } -Args $target,$candidatePath,$localExe,$tag
    if ($LASTEXITCODE) { throw "Update from $from failed" }
    if (!(Test-Path -LiteralPath "$target.previous.bak") -or
        (Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $localExe).Hash) {
        throw 'No verified update on disk'
    }
    "$from -> $tag verified with the previous updater, backup and all $count files"
} finally {
    $zip.Dispose()
    if ((Resolve-Path -LiteralPath $temp).Path -eq $temp -and (Split-Path $temp -Leaf) -match '^ZP-upgrade-[a-f0-9-]{36}$') {
        Remove-Item -LiteralPath $temp -Recurse -Force
    }
}
