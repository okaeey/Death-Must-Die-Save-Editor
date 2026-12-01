param([string]$Output,[string]$JsonAssembly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Output){$Output=Join-Path $root 'out'}
[void](New-Item -ItemType Directory -Force -Path $Output)
$Output=(Resolve-Path -LiteralPath $Output).Path
$sdks=(& dotnet --list-sdks) | Where-Object {$_ -match '^8\.'}
if(!$sdks){throw 'Install the Microsoft .NET 8 SDK to build Death Workshop.'}
$line=$sdks | Where-Object {$_ -match '^8\.0\.425 '} | Select-Object -First 1
if(!$line){$line=$sdks | Select-Object -Last 1}
if($line -notmatch '^(\S+) \[(.+)\]'){throw 'Cannot locate the .NET SDK.'}
$sdk=Join-Path $Matches[2] $Matches[1]
$csc=Join-Path $sdk 'Roslyn\bincore\csc.dll'
if(!$JsonAssembly){$JsonAssembly=Join-Path $sdk 'Containers\tasks\net472\Newtonsoft.Json.dll'}
$expected='40EC63770A5F6279FF76E53490809937D7A61F201CD730C457A121119343658A'
if(!(Test-Path -LiteralPath $JsonAssembly) -or (Get-FileHash -LiteralPath $JsonAssembly).Hash -ne $expected){throw 'Supply the reviewed .NET Framework Json.NET assembly from SDK 8.0.425 using -JsonAssembly.'}
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Numerics','System.Xml','System.Xml.Linq','System.Data','System.Runtime.Serialization') | ForEach-Object {"/r:$framework\$_.dll"}
$common=@('/nologo','/noconfig','/nostdlib+','/langversion:latest','/optimize+','/deterministic+','/debug-',"/pathmap:$root=/_/src","/r:$JsonAssembly")+$refs
$files=Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs'|Sort-Object Name|ForEach-Object FullName
& dotnet $csc @common '/target:winexe' "/win32manifest:$root\src\Workshop.manifest" "/win32icon:$root\src\Workshop.ico" "/out:$Output\DeathWorkshop.exe" @files
if($LASTEXITCODE){throw 'Editor build failed.'}
Copy-Item -LiteralPath $JsonAssembly -Destination "$Output\Newtonsoft.Json.dll" -Force
Copy-Item -LiteralPath "$root\src\Workshop.config" -Destination "$Output\DeathWorkshop.exe.config" -Force
Write-Output "Built $Output\DeathWorkshop.exe"
