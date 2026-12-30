$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Web.Extensions.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll')
$refs = @($refs | ForEach-Object { '/reference:' + (Join-Path $fx $_) })
Push-Location $PSScriptRoot
try {
  New-Item -ItemType Directory -Path bin -Force | Out-Null
  & "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:bin\Skydive.exe /resource:native\Panel.xaml,Panel.xaml @refs native\*.cs
  if ($LASTEXITCODE -ne 0) { throw 'Skydive build failed' }
} finally { Pop-Location }
