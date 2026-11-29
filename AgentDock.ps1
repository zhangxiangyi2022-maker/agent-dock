param(
    [switch]$SelfTest,
    [switch]$Minimized,
    [switch]$Dock,
    [switch]$Mcp,
    [switch]$InstallPlugins,
    [string]$RenderDockPreview = "",
    [string]$RenderFlyoutPreview = "",
    [string]$RenderShowcase = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$env:AGENTDOCK_ROOT = $root
$env:AGENTDOCK_PUBLIC_DIR = Join-Path $root "public"

$refs = @(
    "System.dll",
    "System.Core.dll",
    "System.Security.dll",
    "System.Drawing.dll",
    "System.Windows.Forms.dll",
    "System.Web.Extensions.dll",
    "WindowsBase",
    "PresentationCore",
    "PresentationFramework",
    "System.Xaml"
)

Add-Type -AssemblyName System.Security,System.Windows.Forms,System.Drawing,System.Web.Extensions,WindowsBase,PresentationCore,PresentationFramework,System.Xaml

$csNames = @(
    "src\Models.cs",
    "src\Redactor.cs",
    "src\SettingsStore.cs",
    "src\ShortcutHelper.cs",
    "src\CliResolver.cs",
    "src\TelemetryScanner.cs",
    "src\LocalSummarizer.cs",
    "src\AgentSync.cs",
    "src\PeerRunner.cs",
    "src\QrEncoder.cs",
    "src\McpServer.cs",
    "src\PluginInstaller.cs",
    "src\DwmGlassHelper.cs",
    "src\WpfDockWindow.cs",
    "src\WpfStudioWindow.cs",
    "src\LocalWebServer.cs",
    "src\TrayAppContext.cs",
    "src\SelfTests.cs",
    "src\Program.cs"
)

$paths = @()
foreach ($n in $csNames) {
    $paths += (Join-Path $root $n)
}

Add-Type -Path $paths -ReferencedAssemblies $refs

$cliArgs = New-Object System.Collections.Generic.List[string]
if ($SelfTest) { $cliArgs.Add("--self-test") }
if ($Minimized) { $cliArgs.Add("--minimized") }
if ($Dock) { $cliArgs.Add("--dock") }
if ($Mcp) { $cliArgs.Add("--mcp") }
if ($InstallPlugins) { $cliArgs.Add("--install-plugins") }
if (-not [string]::IsNullOrEmpty($RenderDockPreview)) {
    $cliArgs.Add("--render-dock-preview")
    $cliArgs.Add($RenderDockPreview)
}
if (-not [string]::IsNullOrEmpty($RenderFlyoutPreview)) {
    $cliArgs.Add("--render-flyout-preview")
    $cliArgs.Add($RenderFlyoutPreview)
}
if (-not [string]::IsNullOrEmpty($RenderShowcase)) {
    $cliArgs.Add("--render-showcase")
    $cliArgs.Add($RenderShowcase)
}

$logDir = Join-Path $env:LOCALAPPDATA "AgentDock"
if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Force -Path $logDir | Out-Null }
$errLog = Join-Path $logDir "last-error.log"

try {
    $code = [AgentDock.Program]::Main($cliArgs.ToArray())
    exit $code
} catch {
    $msg = "$(Get-Date -Format o)`n$($_.Exception.ToString())"
    Set-Content -Path $errLog -Value $msg -Encoding UTF8
    if ($SelfTest) {
        Write-Error $msg
    }
    exit 1
}
