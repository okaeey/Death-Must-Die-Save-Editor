param([string]$Output)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Output){$Output=Join-Path $root 'out'}
& "$PSScriptRoot\build.ps1" -Output $Output
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=Join-Path $Output 'DeathWorkshop-1.0.3-Windows.zip'
$tmp=$archive+'.'+[Guid]::NewGuid().ToString('N')+'.pending'
$files=[ordered]@{
    'DeathWorkshop.exe'="$Output\DeathWorkshop.exe"
    'DeathWorkshop.exe.config'="$Output\DeathWorkshop.exe.config"
    'LICENSE'="$root\LICENSE"
    'Newtonsoft.Json.dll'="$Output\Newtonsoft.Json.dll"
    'README.md'="$root\README.md"
    'THIRD-PARTY-NOTICES.txt'="$root\THIRD-PARTY-NOTICES.txt"
}
try{
    $z=[IO.Compression.ZipFile]::Open($tmp,'Create')
    try{
        foreach($key in $files.Keys){
            $entry=$z.CreateEntry($key,'Optimal')
            $entry.LastWriteTime=[DateTimeOffset]::new(2026,1,1,0,0,0,[TimeSpan]::Zero)
            $target=$entry.Open()
            try{
                $source=[IO.File]::OpenRead($files[$key])
                try{$source.CopyTo($target)}finally{$source.Dispose()}
            }finally{$target.Dispose()}
        }
    }finally{$z.Dispose()}
    $z=[IO.Compression.ZipFile]::OpenRead($tmp)
    try{
        if($z.Entries.Count -ne $files.Count){throw 'Unexpected package contents.'}
        foreach($entry in $z.Entries){$stream=$entry.Open();$sha=[Security.Cryptography.SHA256]::Create()
            try{$hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$sha.Dispose();$stream.Dispose()}
            if($hash -ne (Get-FileHash -LiteralPath $files[$entry.FullName]).Hash){throw 'Package checksum mismatch.'}
        }
    }finally{$z.Dispose()}
    if(Test-Path -LiteralPath $archive){[IO.File]::Replace($tmp,$archive,[System.Management.Automation.Language.NullString]::Value)}else{[IO.File]::Move($tmp,$archive)}
    $hash=(Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText($archive+'.sha256', "$hash  $([IO.Path]::GetFileName($archive))`n", [Text.ASCIIEncoding]::new())
    Write-Output "$hash  $archive"
}finally{if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}}
