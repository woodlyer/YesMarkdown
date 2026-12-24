param(
    [Parameter(Mandatory=$true)][string]$InputDll,
    [Parameter(Mandatory=$true)][string]$Platform,
    [Parameter(Mandatory=$true)][string]$ProjectDir,
    [Parameter(Mandatory=$true)][string]$ToolsSdkDir,
    [Parameter(Mandatory=$true)][string]$DllExportLib
)

$ErrorActionPreference = 'Stop'

# Ensure English ildasm.exe + 1033\IlDasmrc.dll exist in ToolsSdkDir (fixes Chinese/non-English Windows ildasm '// Code size' parsing bug)
if (-not (Test-Path (Join-Path $ToolsSdkDir "ildasm.exe"))) {
    New-Item -ItemType Directory -Force -Path (Join-Path $ToolsSdkDir "1033") | Out-Null
    $sysSdk = "C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools"
    Copy-Item (Join-Path $sysSdk "ildasm.exe") (Join-Path $ToolsSdkDir "ildasm.exe") -Force
    if (Test-Path (Join-Path $sysSdk "1033\IlDasmrc.dll")) {
        Copy-Item (Join-Path $sysSdk "1033\IlDasmrc.dll") (Join-Path $ToolsSdkDir "1033\IlDasmrc.dll") -Force
    }
}

Add-Type -Path $DllExportLib

Add-Type -ReferencedAssemblies $DllExportLib -TypeDefinition @"
using System;
using RGiesecke.DllExport;

public class SimpleServiceProvider : IServiceProvider
{
    private readonly IDllExportNotifier _notifier = new DllExportNotifier();
    public object GetService(Type serviceType)
    {
        if (serviceType == typeof(IDllExportNotifier)) return _notifier;
        return null;
    }
}
"@

$sp = New-Object SimpleServiceProvider
$iv = New-Object RGiesecke.DllExport.InputValuesCore($sp)
$iv.InputFileName = [System.IO.Path]::GetFullPath($InputDll)
$iv.OutputFileName = $iv.InputFileName
$iv.RootDirectory = [System.IO.Path]::GetFullPath($ProjectDir)
$iv.SdkPath = [System.IO.Path]::GetFullPath($ToolsSdkDir)
$iv.FrameworkPath = "C:\Windows\Microsoft.NET\Framework\v4.0.30319"
$iv.EmitDebugSymbols = $true
$iv.DllExportAttributeFullName = "RGiesecke.DllExport.DllExportAttribute"
$iv.DllExportAttributeAssemblyName = "RGiesecke.DllExport.Metadata"
$iv.Cpu = if ($Platform -eq "x64") { [RGiesecke.DllExport.CpuPlatform]::X64 } else { [RGiesecke.DllExport.CpuPlatform]::X86 }

$weaver = New-Object RGiesecke.DllExport.DllExportWeaver($sp)
$weaver.InputValues = $iv
$weaver.Run()
Write-Host "ExportNppDll: Successfully exported unmanaged entry points for $Platform -> $InputDll"
