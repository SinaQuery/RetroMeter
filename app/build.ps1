# RetroMeter. Creator: Sina Jahanbakhsh
# Builds RetroMeter.exe with the C# compiler that is part of Windows. Nothing to install.
#   powershell -ExecutionPolicy Bypass -File build.ps1
#   -Test makes RetroMeter-test.exe instead: no administrator rights, extra test options.
param([switch]$Test, [string]$OutDir = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$name = if ($Test) { 'RetroMeter-test' } else { 'RetroMeter' }
$level = if ($Test) { 'asInvoker' } else { 'requireAdministrator' }

$obj = Join-Path $env:TEMP "retrometer-build-$PID"
New-Item -ItemType Directory -Force $obj, $OutDir | Out-Null
try {
    @"
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="RetroMeter"/>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2"><security><requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
    <requestedExecutionLevel level="$level" uiAccess="false"/>
  </requestedPrivileges></security></trustInfo>
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1"><application>
    <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/>
  </application></compatibility>
  <application xmlns="urn:schemas-microsoft-com:asm.v3"><windowsSettings>
    <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true</dpiAware>
  </windowsSettings></application>
</assembly>
"@ | Out-File "$obj\app.manifest" -Encoding utf8

    $refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Xml.dll','System.Xaml.dll','System.Web.Extensions.dll' | ForEach-Object { "/r:$fw\$_" }
    $refs += 'WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','UIAutomationTypes.dll' | ForEach-Object { "/r:$wpf\$_" }
    $refs += 'LibreHardwareMonitorLib.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll' | ForEach-Object { "/r:$PSScriptRoot\lib\$_" }
    $res = Get-ChildItem "$PSScriptRoot\lib\*.dll" | ForEach-Object { "/resource:$($_.FullName),lib.$($_.Name)" }
    $res += "/resource:$PSScriptRoot\src\MainWindow.xaml,MainWindow.xaml"
    $res += "/resource:$PSScriptRoot\lib\native\WebView2Loader.dll,native.WebView2Loader.dll"
    $res += Get-ChildItem "$PSScriptRoot\src\ui" -File | ForEach-Object { "/resource:$($_.FullName),ui.$($_.Name)" }
    $define = if ($Test) { '/define:TEST' } else { '/define:RELEASE' }

    & "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /utf8output /warn:4 $define "/out:$OutDir\$name.exe" `
        "/win32manifest:$obj\app.manifest" "/win32icon:$PSScriptRoot\src\RetroMeter.ico" $refs $res (Get-ChildItem "$PSScriptRoot\src\*.cs").FullName
    if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
    "Built $OutDir\$name.exe ($([math]::Round((Get-Item "$OutDir\$name.exe").Length / 1MB, 1)) MB)"
}
finally { Remove-Item -Recurse -Force $obj }
