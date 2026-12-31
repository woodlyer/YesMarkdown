$ErrorActionPreference = 'Stop'

if (Test-Path Release) { Remove-Item Release -Recurse -Force }
New-Item -ItemType Directory -Force -Path "Release\lib", "Release\YesMarkdown-x64\lib", "Release\YesMarkdown-x64\assets", "Release\YesMarkdown-x86\lib", "Release\YesMarkdown-x86\assets" | Out-Null

# Copy shared managed DLLs
Copy-Item -Force -Recurse -Path YesMarkdown.MarkdigWrapper\bin\Release\*.dll -Destination Release\lib\
Copy-Item -Force -Recurse -Path YesMarkdown.Common\bin\Release\*.dll -Destination Release\lib\
Copy-Item -Force -Recurse -Path YesMarkdown.Webview2Viewer\bin\Release\*.dll -Destination Release\lib\

function Build-PluginFolder($dllPath, $targetFolder, $targetPlatform)
{
    Copy-Item -Force -Path $dllPath -Destination $targetFolder
    Copy-Item -Force -Recurse -Path "Release\lib\*" -Destination "$targetFolder\lib\"

    # Only include the WebView2Loader.dll matching this package's architecture
    $rid = "win-$targetPlatform"
    $runtimeSrc = "YesMarkdown.Webview2Viewer\bin\Release\runtimes\$rid"
    if (Test-Path $runtimeSrc) {
        New-Item -ItemType Directory -Force -Path "$targetFolder\lib\runtimes\$rid" | Out-Null
        Copy-Item -Force -Recurse -Path "$runtimeSrc\*" -Destination "$targetFolder\lib\runtimes\$rid\"
    }

    Copy-Item -Force -Recurse -Path "YesMarkdown\assets\*" -Destination "$targetFolder\assets\"
    Copy-Item -Force -Path "YesMarkdown\style.css", "YesMarkdown\style-dark.css", "README.md", "License.txt" -Destination $targetFolder

    $ver = (Get-Item $dllPath).VersionInfo.FileVersion
    $zipName = "Release\YesMarkdown-$ver-$targetPlatform.zip"
    Compress-Archive -Path "$targetFolder\*" -DestinationPath $zipName -Force
    Write-Host "Packaged: $zipName"
}

if (Test-Path "YesMarkdown\bin\Release-x64\YesMarkdown.dll") {
    Build-PluginFolder "YesMarkdown\bin\Release-x64\YesMarkdown.dll" "Release\YesMarkdown-x64" "x64"
}
if (Test-Path "YesMarkdown\bin\Release\YesMarkdown.dll") {
    Build-PluginFolder "YesMarkdown\bin\Release\YesMarkdown.dll" "Release\YesMarkdown-x86" "x86"
}
