param(
    [ValidateSet('Get', 'Set')]
    [string]$Action = 'Get',
    [ValidateSet('A', 'B')]
    [string]$Role
)

$ErrorActionPreference = 'Stop'
$projectPath = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..')).FullName
$normalizedPath = $projectPath.TrimEnd([char[]]@('\', '/')).ToUpperInvariant()
$hasher = [System.Security.Cryptography.SHA256]::Create()
try {
    $hash = $hasher.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($normalizedPath))
} finally {
    $hasher.Dispose()
}
$projectKey = [BitConverter]::ToString($hash).Replace('-', '').ToLowerInvariant()

# A process-scoped override lets a test keep all its files in a temporary directory.
$roleRoot = $env:UNITY_JAM_ROLE_ROOT
if ([string]::IsNullOrWhiteSpace($roleRoot)) {
    $roleRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'UnityGameJam/Roles'
}
$roleFile = Join-Path $roleRoot "$projectKey.txt"

if ($Action -eq 'Set') {
    if (-not $Role) { throw 'Set requires -Role A or -Role B.' }
    [System.IO.Directory]::CreateDirectory($roleRoot) | Out-Null
    $Role = $Role.ToUpperInvariant()
    [System.IO.File]::WriteAllText($roleFile, $Role)
    Write-Output $Role
    return
}

if (-not (Test-Path -LiteralPath $roleFile -PathType Leaf)) {
    Write-Output 'UNSET'
    return
}
$savedRole = (Get-Content -Raw -LiteralPath $roleFile).Trim()
if ($savedRole -cnotmatch '^[AB]$') {
    throw 'Invalid local project role. Ask the user to choose A or B before setting it again.'
}
Write-Output $savedRole
