$ErrorActionPreference = 'Stop'
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuildpath = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath
$msbuild = Join-Path $msbuildpath 'MSBuild\Current\Bin\MSBuild.exe'

& $msbuild YesMarkdown.sln /restore /p:RestorePackagesConfig=true /t:Clean,Build /p:Configuration=Release /p:Platform=x86 /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $msbuild YesMarkdown.sln /restore /p:RestorePackagesConfig=true /t:Clean,Build /p:Configuration=Release /p:Platform=x64 /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
