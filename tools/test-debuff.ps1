param([string]$Game = 'D:\SteamLibrary\steamapps\common\Hollow Knight Silksong', [string]$ReusableFixture = '', [switch]$WithPrepatcher, [switch]$DoctorReplay)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot\..
$root = Join-Path (Get-Location) ('.local\debuff-smoke-' + [Guid]::NewGuid().ToString('N'))
if ($ReusableFixture) {
    if ($ReusableFixture -notmatch '^debuff-smoke-[0-9a-f]{32}$') { throw 'Invalid fixture name.' }
    $root=Join-Path (Get-Location) ('.local\' + $ReusableFixture)
}
$exe = Join-Path $Game 'Hollow Knight Silksong.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Game executable not found.' }
if (Get-Process -Name 'Hollow Knight Silksong' -ErrorAction SilentlyContinue) { throw 'Close the running game before running the smoke fixture.' }
if (!(Test-Path -LiteralPath 'dist\Jokes.dll')) { throw 'Build Jokes first.' }
$runtime = Join-Path $root 'BepInEx'
New-Item -ItemType Directory -Force -Path "$runtime\plugins\Jokes","$runtime\plugins\AssetHelper","$runtime\plugins\I18N","$runtime\patchers","$runtime\core" | Out-Null
Copy-Item -LiteralPath (Join-Path (Get-Location) '.local\bepinex\BepInEx\core') -Destination $runtime -Recurse -Force
Copy-Item .local\monodetour-core\core\*.dll "$runtime\core"
Copy-Item .local\monodetour\patchers\*.dll "$runtime\patchers"
Copy-Item .local\assethelper\plugins\*.dll "$runtime\plugins\AssetHelper"
Copy-Item .local\i18n\*.dll "$runtime\plugins\I18N"
if ($WithPrepatcher) {
    $prepatcher = '.local\architect-dep-SilksongPrepatcher'
    if (!(Test-Path -LiteralPath "$prepatcher\patchers\SilksongPrepatcher.dll")) { throw 'SilksongPrepatcher dependency not cached.' }
    New-Item -ItemType Directory -Force -Path "$runtime\patchers\silksong_modding-SilksongPrepatcher","$runtime\plugins\silksong_modding-SilksongPrepatcher" | Out-Null
    Copy-Item "$prepatcher\patchers\*.dll" "$runtime\patchers\silksong_modding-SilksongPrepatcher"
    Copy-Item "$prepatcher\plugins\*.dll" "$runtime\plugins\silksong_modding-SilksongPrepatcher"
} elseif (Test-Path -LiteralPath "$runtime\patchers\silksong_modding-SilksongPrepatcher") {
    throw 'This fixture has prepatcher enabled; use -WithPrepatcher or a fresh fixture.'
}
Copy-Item -LiteralPath 'dist\Jokes.dll' -Destination "$runtime\plugins\Jokes"
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$refs = @("/r:$runtime\core\BepInEx.dll","/r:$runtime\core\0Harmony.dll","/r:$framework\netstandard.dll")
foreach ($module in @('UnityEngine','UnityEngine.CoreModule')) { $refs += '/r:' + (Join-Path (Get-Location) ".local\unity\$module.dll") }
& $csc /nologo /langversion:5 /codepage:65001 /nowarn:1684 /target:library "/out:$runtime\plugins\DebuffSmoke.dll" @refs 'tests\DebuffSmoke.cs'
if ($LASTEXITCODE) { throw 'Smoke fixture compilation failed.' }
$trace = Join-Path $root 'trace.txt'
$log = Join-Path $root 'player.log'
Set-Content -LiteralPath $trace -Value ''
$oldEnabled=$env:JOKES_DEBUFF_SMOKE
$oldTrace=$env:JOKES_DEBUFF_TRACE
$oldDoctor=$env:JOKES_DOCTOR_REPLAY
try {
    $env:JOKES_DEBUFF_SMOKE='1'
    $env:JOKES_DOCTOR_REPLAY=if($DoctorReplay){'1'}else{'0'}
    $env:JOKES_DEBUFF_TRACE=$trace
    $args = "--doorstop-enabled true --doorstop-target-assembly `"$runtime\core\BepInEx.Preloader.dll`" -screen-fullscreen 0 -screen-width 900 -screen-height 600 -logFile `"$log`""
    $proc=Start-Process -FilePath $exe -ArgumentList $args -WorkingDirectory $Game -WindowStyle Hidden -PassThru
    Write-Output "Running isolated fixture PID=$($proc.Id); logs: $root"
    if (!$proc.WaitForExit(240000)) { Stop-Process -Id $proc.Id -Force; throw "Fixture timed out. Logs: $root" }
    if (Test-Path -LiteralPath $trace) { Get-Content -LiteralPath $trace }
    if (!(Test-Path -LiteralPath $trace) -or !(Select-String -LiteralPath $trace -Pattern '^Errors=0$' -Quiet) -or $proc.ExitCode -ne 0) {
        throw "Smoke failed. Exit=$($proc.ExitCode), logs: $root"
    }
} finally {
    $env:JOKES_DEBUFF_SMOKE=$oldEnabled
    $env:JOKES_DEBUFF_TRACE=$oldTrace
    $env:JOKES_DOCTOR_REPLAY=$oldDoctor
}
