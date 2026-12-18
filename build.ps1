$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$bin = Join-Path $root 'bin'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Get-ChildItem "${env:ProgramFiles(x86)}\Microsoft Visual Studio", "$env:ProgramFiles\Microsoft Visual Studio" -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\Roslyn\\csc\.exe$' } |
    Sort-Object { $_.VersionInfo.FileVersion } -Descending |
    Select-Object -First 1

if (-not $compiler) { throw 'No Roslyn C# compiler found (install Visual Studio Build Tools).' }

New-Item -ItemType Directory -Force $bin | Out-Null

$frameworkReferences = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll', 'System.IO.Compression.dll'
$arguments = @(
    '/nologo', '/noconfig', '/target:winexe', '/platform:anycpu', '/optimize+', '/langversion:latest', '/nowarn:CS1701,CS1702,CS0649,CS0414,CS0169',
    "/out:$bin\Curio.exe",
    "/win32icon:$root\res\curio.ico",
    "/win32manifest:$root\res\app.manifest",
    "/resource:$root\res\curio.ico,curio.ico"
)
$arguments += $frameworkReferences | ForEach-Object { "/reference:$(Join-Path $framework $_)" }
$arguments += (Get-ChildItem "$root\src" -Filter *.cs).FullName

& $compiler.FullName @arguments
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Host "Built $bin\Curio.exe"
