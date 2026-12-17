# Explicit integration test. Imports only in a freshly allocated scratch directory and
# never addresses an existing OWLCMS instance. No browser, WSL or USB devices required.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Destination, [string]$Fixture)
$ErrorActionPreference = 'Stop'
$program = (Resolve-Path -LiteralPath "$Destination\programa").Path
if (!$Fixture) { $Fixture = "$program\ejemplo.json" }
$fixturePath = (Resolve-Path -LiteralPath $Fixture).Path
$target = (Resolve-Path -LiteralPath "$PSScriptRoot\..\..\..\target").Path
$profile = Join-Path $target ('desktop-smoke-' + [Guid]::NewGuid().ToString('N'))
$data = Join-Path $profile 'OWLCMS-Edu3D-Escritorio\datos'
New-Item -ItemType Directory -Path $data | Out-Null
Write-Output "Test profile: $profile"

function Get-DesktopTestPorts {
    $sockets = @()
    try {
        foreach ($index in 1..3) {
            $socket = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
            $socket.Start()
            $sockets += $socket
            $socket.LocalEndpoint.Port
        }
    } finally { foreach ($socket in $sockets) { $socket.Stop() } }
}

function Invoke-DesktopStartup([bool]$import) {
    $ports = @(Get-DesktopTestPorts)
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = "$program\runtime\bin\java.exe"
    $info.WorkingDirectory = $data
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.Arguments = '-Dowlcms.desktop=true --enable-native-access=ALL-UNNAMED --add-opens=jdk.unsupported/sun.misc=ALL-UNNAMED --add-opens=java.base/jdk.internal.misc=ALL-UNNAMED -XX:MaxRAMPercentage=60 -cp "' + $program + '\classes;' + $program + '\owlcms.jar" app.owlcms.MainWrapper'
    $vars = $info.EnvironmentVariables
    foreach ($name in @($vars.Keys)) {
        if ($name -match '^(OWLCMS_|POSTGRES_|DATABASE_URL|JDBC_DATABASE_|JAVA_TOOL_OPTIONS|_JAVA_OPTIONS|JDK_JAVA_OPTIONS)') {
            $vars.Remove($name)
        }
    }
    $vars['LOCALAPPDATA'] = $profile
    $vars['OWLCMS_LOCALONLY'] = 'true'
    $vars['OWLCMS_LOCALDIR'] = "$program\local"
    $vars['OWLCMS_ENABLEEMBEDDEDMQTT'] = 'true'
    $vars['OWLCMS_ENABLEEVENTFORWARDING'] = 'false'
    $vars['OWLCMS_LOCALE'] = 'es_ES'
    $vars['OWLCMS_MEMORYMODE'] = 'false'
    $vars['OWLCMS_PORT'] = [string]$ports[0]
    $vars['OWLCMS_MQTTPORT'] = [string]$ports[1]
    $vars['OWLCMS_MQTTWSPORT'] = [string]$ports[2]
    if ($import) { $vars['OWLCMS_LOADJSON'] = $fixturePath }
    $child = [Diagnostics.Process]::Start($info)
    try {
        $errors = $child.StandardError.ReadToEndAsync()
        $clock = [Diagnostics.Stopwatch]::StartNew()
        do {
            $pending = $child.StandardOutput.ReadLineAsync()
            if (!$pending.Wait(120000) -or $clock.Elapsed.TotalSeconds -gt 120) { throw 'Startup timeout' }
            $line = $pending.Result
            if ($null -eq $line) { throw 'Server exited before signalling readiness' }
        } until ($line -eq 'OWLCMS-DESKTOP READY MQTT')
        $listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
        foreach ($port in $ports) {
            $endpoints = @($listeners | Where-Object { $_.Port -eq $port })
            if ($endpoints.Count -ne 1 -or $endpoints[0].Address.ToString() -ne '127.0.0.1') { throw "Loopback $port" }
        }
        Write-Output "Ready on loopback only. HTTP/MQTT/WS $ports, startup import=$import"
    } finally {
        $child.StandardInput.Close()
        if ($null -ne $pending -and !$pending.IsCompleted) { [void]$pending.Wait(20000) }
        $rest = $child.StandardOutput.ReadToEndAsync()
        if (!$child.WaitForExit(45000)) { throw "Shutdown timeout for test process $($child.Id)" }
        $exitCode = $child.ExitCode
        $child.Dispose()
    }
    if ($exitCode -ne 0 -or !$rest.Result.Contains('OWLCMS-DESKTOP STOPPING')) { throw "Unexpected exit $exitCode" }
    if (!(Test-Path -LiteralPath "$data\database\owlcms-h2v2.mv.db")) { throw 'Missing local database' }
    $busy = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port
    foreach ($port in $ports) { if ($busy -contains $port) { throw "Still listening on $port" } }
    Write-Output 'Clean shutdown, local database present, ports released.'
}

Invoke-DesktopStartup $true
Invoke-DesktopStartup $false
