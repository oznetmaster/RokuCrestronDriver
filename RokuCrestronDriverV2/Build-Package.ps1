# Copyright (c) 2026 Neil Colvin.
# Licensed under MIT with Commons Clause. See LICENSE in the repository root.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ManifestUtilPath,
    [Parameter(Mandatory)][string]$CompatibilityScript,
    [Parameter(Mandatory)][string]$DevToolsConsole,
    [Parameter(Mandatory)][string]$ILRepack,
    [string]$BuildAutomation = (Join-Path $PSScriptRoot '../../BuildAutomation'),
    [string]$CecilPath,
    [switch]$NoRestore,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$manifest = (Resolve-Path -LiteralPath $ManifestUtilPath).Path
$patch = (Resolve-Path -LiteralPath $CompatibilityScript).Path
if ([Reflection.AssemblyName]::GetAssemblyName($manifest).Version -notlike '30.*') {
    throw 'Use Crestron ManifestUtil 30.'
}

$name = 'RokuCrestronDriverV2'
$definition = Get-Content -LiteralPath (Join-Path $PSScriptRoot "$name.json") -Raw | ConvertFrom-Json
$version = $definition.GeneralInformation.DriverVersion
$project = Join-Path $PSScriptRoot "$name.csproj"
$buildArguments = @('build', $project, '-c', 'Release')
if ($NoRestore) { $buildArguments += '--no-restore' }
if (!$NoBuild) {
    dotnet @buildArguments
    if ($LASTEXITCODE -ne 0) { throw 'The Roku driver did not build.' }
}

$bin = Join-Path $PSScriptRoot 'bin/Release/net472'
$payload = Join-Path $bin ('patched/' + [Guid]::NewGuid().ToString('N') + "/$name.dll")
$framework = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
$driverAssembly = Join-Path $bin "$name.dll"
$dependencies=Get-ChildItem -LiteralPath $bin -Filter '*.dll' | Where-Object Name -match '^(RokuEcpClient|HomePlaybackProtection|Renci\.SshNet|Microsoft\.Extensions\.(Logging|DependencyInjection)\.Abstractions|System\.(Formats\.Asn1|Diagnostics\.DiagnosticSource)|BouncyCastle\.Cryptography|Microsoft\.Bcl\.(AsyncInterfaces|Memory)|System\.(Buffers|Memory|Numerics\.Vectors|Runtime\.CompilerServices\.Unsafe|Threading\.Tasks\.Extensions))\.dll$'
$mergeList = Join-Path $bin 'merge_inputs.txt'
@($driverAssembly; $dependencies.FullName) | Set-Content $mergeList -Encoding utf8NoBOM
$merged = Join-Path $bin "merged/$name.dll"
& "$BuildAutomation/DriverPackaging/ILRepackMerge.ps1" -TargetPath $driverAssembly -OutputPath $merged -InputListFile $mergeList -LibDir $bin -ToolDirectory $ILRepack -FxRefDir $framework -FxRuntimeDir "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if ($LASTEXITCODE) {throw 'Roku merge failed.'}
$patchArguments = @{ AssemblyPath = $merged; OutputPath = $payload; ReferenceAssemblyDirectory = $framework; SdkLibDir = $bin }
if ($CecilPath) { $patchArguments.CecilPath = (Resolve-Path -LiteralPath $CecilPath).Path }
& $patch @patchArguments
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $payload)) { throw 'Crestron Mono compatibility patching failed.' }

$output = Join-Path $PSScriptRoot "artifacts/$version"
if (Test-Path -LiteralPath $output) { throw 'Use a new driver version or preserve the previous package before rebuilding.' }
New-Item -ItemType Directory -Path $output | Out-Null
$driverAssembly = Join-Path $bin "$name.dll"
$mergeInputs = Join-Path $output 'merge-inputs.txt'
Copy-Item -LiteralPath $mergeList -Destination $mergeInputs
$inventory = Join-Path $PSScriptRoot 'dependency-notices.json'
$include = Join-Path (Split-Path -Parent $payload) 'IncludeInPkg'
New-Item -ItemType Directory -Path $include | Out-Null
$receipt = Join-Path $output 'notices-stage.json'
$report = Join-Path $output 'packaged-notices.json'
& $DevToolsConsole submission dependency-notices stage --manifest $inventory --merge-inputs $mergeInputs --driver-assembly $driverAssembly --include-directory $include --receipt $receipt
if ($LASTEXITCODE -ne 0) { throw 'Dependency notice staging failed.' }
dotnet exec --roll-forward LatestMajor $manifest --file $payload --lib $bin --output $output --output-format json
if ($LASTEXITCODE -ne 0) { throw 'ManifestUtil did not package the Roku driver.' }
& $DevToolsConsole submission dependency-notices verify --manifest $inventory --merge-inputs $mergeInputs --driver-assembly $driverAssembly --receipt $receipt --package (Join-Path $output "$name.pkg") --report $report
if ($LASTEXITCODE -ne 0) { throw 'Packaged dependency notice verification failed.' }

$metadata = Get-Content -LiteralPath (Join-Path $output "$name.dat") -Raw | ConvertFrom-Json
if ($metadata.driverVersion -ne $version -or $metadata.deviceType -ne 'Video Server' -or
    $metadata.extensionDeviceData.isExtensionDevice -ne $false) { throw 'The package is not the expected native Video Server version.' }
Get-FileHash -LiteralPath (Join-Path $output "$name.pkg") -Algorithm SHA256
