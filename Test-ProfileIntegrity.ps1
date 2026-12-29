param([Parameter(Mandatory=$true)][string]$Archive)
$ErrorActionPreference = 'Stop'
if ((Get-FileHash -LiteralPath $Archive).Hash -notin @(
    'E4A47D4B4E0E6AE5A0B79AF3BF920FCFB32DCFE245B701F51C624D805A7F1B04',
    '9EEEDAFEC414C558103BFF77496A928168DFFE9641BB70424CC463DB7F432C36'
)) { throw 'Expected original beta 15 or 16 release ZIP' }
$src = Join-Path $PSScriptRoot 'ZapretPanel-src'
$code = [IO.File]::ReadAllText("$src\Engines.cs")
$methods = foreach ($name in 'VerifiedLines','EngineNames') {
    $match = [regex]::Match($code, "(?ms)^    string\[\] $name\(.*?^    }")
    if (!$match.Success) { throw "Missing $name" }
    'public ' + $match.Value
}
Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
public class ProfileIntegrityTest {
    public string root;
    public bool modern;
    public Dictionary<string,string> componentHashes = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    string PathOf(string path) { return Path.Combine(root, path); }
    $($methods -join [Environment]::NewLine)
}
"@
Add-Type -AssemblyName System.IO.Compression.FileSystem
$test = New-Object ProfileIntegrityTest
$temp = Join-Path ([IO.Path]::GetTempPath()) ('ZP-profile-test-' + [guid]::NewGuid())
$test.root = $temp
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
try {
    [void][IO.Directory]::CreateDirectory("$temp\zapret2")
    foreach ($line in Get-Content "$src\components.sha256","$src\profiles.sha256") {
        if ($line -notmatch '^(?<key>(zapret2\\)?general[^\\/]*\.bat) (?<digest>[A-F0-9]{64})$') { continue }
        $key = $Matches.key
        $test.componentHashes.Add($key,$Matches.digest)
        $entry = $zip.GetEntry('ZapretPanel/' + $key.Replace('\','/'))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,"$temp\$key")
    }
    foreach ($modern in $false,$true) {
        $test.modern = $modern
        $dir = if ($modern) { "$temp\zapret2" } else { $temp }
        $expected = if ($modern) { 24 } else { 22 }
        [IO.File]::WriteAllText("$dir\general-unknown.bat",'')
        $names = $test.EngineNames($modern)
        if ($names.Count -ne $expected -or $names -contains 'general-unknown') { throw 'Profile list mismatch' }
        foreach ($name in $names) {
            if (!$test.VerifiedLines("$name.bat").Length) { throw "Empty profile $name" }
        }
        [IO.File]::AppendAllText("$dir\general.bat",' ')
        foreach ($name in 'general.bat','general-unknown.bat') {
            try { $null = $test.VerifiedLines($name); throw "Accepted $name" }
            catch [IO.InvalidDataException] { if ($name -ne 'general-unknown.bat') { throw } }
            catch [IO.IOException] { if ($name -ne 'general.bat') { throw } }
        }
        "Modern=$modern. Verified $expected originals, rejected changed and unknown profiles."
    }
} finally {
    $zip.Dispose()
    if ((Resolve-Path -LiteralPath $temp).Path -eq $temp -and (Split-Path $temp -Leaf) -match '^ZP-profile-test-[a-f0-9-]{36}$') {
        Remove-Item -LiteralPath $temp -Recurse -Force
    }
}
