# Windows x64, .NET Framework 4.8. No Visual Studio installation or global package cache required.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Destination,[switch]$ChecksOnly)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$dest = (Resolve-Path -LiteralPath $Destination).Path
$sdk = Join-Path $root 'target\desktop-sdk'
$version = '1.0.4402.50'
$file = "microsoft.web.webview2.$version.nupkg"
$sha = 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force -Path $sdk | Out-Null
if (!(Test-Path -LiteralPath "$sdk\$file")) {
    $source = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/$file"
    curl.exe -fsSL --proto '=https' --retry 2 -o "$sdk\$file" $source
    if ($LASTEXITCODE) {throw $source}
}
$actual = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes("$sdk\$file"))).Replace('-','')
if ($actual -ne $sha) {throw "SHA256 $file"}
tar.exe -xf "$sdk\$file" -C $sdk lib/net462 runtimes/win-x64/native LICENSE.txt NOTICE.txt
if ($LASTEXITCODE) {throw $file}
$core = "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll"
$wpf = "$sdk\lib\net462\Microsoft.Web.WebView2.Wpf.dll"
foreach ($path in $core,$wpf,"$sdk\runtimes\win-x64\native\WebView2Loader.dll") {
    Copy-Item -LiteralPath $path -Destination $dest -Force
}
foreach ($name in 'LICENSE.txt','NOTICE.txt') {
    Copy-Item -LiteralPath "$sdk\$name" -Destination "$dest\WebView2-$name" -Force
}
# Embed existing OWLCMS captions and the desktop translation proposal. These files are never modified.
$translations = "$root\shared\src\main\resources\i18n"
$csv = Import-Csv -Encoding UTF8 -LiteralPath "$translations\translation4.csv"
$proposal = Import-Csv -Encoding UTF8 -Delimiter "`t" -LiteralPath "$translations\desktop_windows.tsv"
$keys = @(
    'Home','Preparation','WeighIn','Group','Platform','Competition','Announcer','Athlete','RefereeDecisions',
    'Timekeeper','Marshall','Registration','Jury_Keypad','Documents.Title','Admin.Title','ShortTitle.Lifting',
    'PlatesCollarBarbell','TestButtons.Title','Results','StartDisplays','DisplayParameters.PublicDisplay',
    'AttemptBoard','JuryScoreboard.Title','PublicMsg.Medals','Referees_Jury',
    'VideoStreaming','Simulation.Start','Simulation.Stop','Platform.Restarting','Download.failed','Save','Crud.Saved',
    'Error','Documentation_Menu','Refresh','Close','Print','TechnicalOfficials','Admin.Server'
)
$keep = $csv | Where-Object { $keys -ccontains $_.key }
foreach ($key in $keys) { if ($keep.key -cnotcontains $key) {throw "i18n: $key"} }
$columns = $csv[0].PSObject.Properties.Name
$lines = @($columns -join "`t")
foreach ($row in @($keep) + @($proposal)) {
    $values = foreach ($column in $columns) { ([string]$row.$column) -replace '[\r\n\t]+',' ' }
    $lines += $values -join "`t"
}
[IO.File]::WriteAllLines("$sdk\captions.tsv",$lines,[Text.Encoding]::UTF8)
$common = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/langversion:5',
    "/resource:$sdk\captions.tsv,captions.tsv")
$model = @("$PSScriptRoot\Settings.cs","$PSScriptRoot\Translator.cs")
& "$framework\csc.exe" @common /target:exe "/out:$sdk\DesktopChecks.exe" @model "$PSScriptRoot\tests\DesktopChecks.cs"
if ($LASTEXITCODE) {throw 'DesktopChecks.cs'}
& "$sdk\DesktopChecks.exe" "$root\owlcms\src\main\java\app\owlcms\nui" $PSScriptRoot
if ($LASTEXITCODE) {throw 'DesktopChecks.exe'}
if ($ChecksOnly) {return}
$references = @("$framework\WPF\PresentationFramework.dll","$framework\WPF\PresentationCore.dll",
    "$framework\WPF\WindowsBase.dll","$framework\System.Xaml.dll","$framework\System.Windows.Forms.dll",
    "$framework\System.Drawing.dll",$core,$wpf) | ForEach-Object {"/reference:$_"}
$extra = @("$PSScriptRoot\Program.cs","$PSScriptRoot\Launcher.cs","$PSScriptRoot\Service.cs",
    "$PSScriptRoot\ScreenWindow.cs","$PSScriptRoot\Workspace.cs")
& "$framework\csc.exe" @common @references /target:winexe "/out:$dest\OWLCMS.exe" `
    "/win32icon:$dest\programa\owlcms.ico" "/win32manifest:$PSScriptRoot\app.manifest" `
    "/resource:$PSScriptRoot\Launcher.xaml,Launcher.xaml" "/resource:$PSScriptRoot\Screen.xaml,Screen.xaml" @model @extra
if ($LASTEXITCODE) {throw 'OWLCMS.exe'}
Copy-Item -LiteralPath "$PSScriptRoot\OWLCMS.exe.config","$PSScriptRoot\Instalar.cmd","$PSScriptRoot\LEEME.txt" -Destination $dest -Force
Write-Output "$dest\OWLCMS.exe"
