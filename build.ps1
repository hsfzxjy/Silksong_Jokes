param([string]$Python = '')
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$pyArgs = @()
if (!$Python) {
    if (Get-Command py -ErrorAction SilentlyContinue) { $Python = 'py'; $pyArgs = @('-3') }
    else { $Python = 'python' }
}
function Invoke-Python([string[]]$Arguments) {
    & $Python @pyArgs @Arguments
    if ($LASTEXITCODE) { throw "Python failed ($LASTEXITCODE): $Arguments" }
}
function Get-Dependency($name, $url, $hash) {
    $archive = Join-Path $cache $name
    if (!(Test-Path -LiteralPath $archive)) {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $archive
    }
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -cne $hash) {
        throw "Unexpected SHA-256 for $archive. Remove the bad download before retrying."
    }
    $target = Join-Path $cache ([IO.Path]::GetFileNameWithoutExtension($name))
    Invoke-Python @('-m', 'zipfile', '-e', $archive, $target)
    return $target
}

$version = (Get-Content VERSION -Raw).Trim()
if ($version -notmatch '\A[0-9]+\.[0-9]+\.[0-9]+\z') { throw 'VERSION must be MAJOR.MINOR.PATCH.' }
$cache = Join-Path $PSScriptRoot '.local'
$build = Join-Path $PSScriptRoot '.build'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $cache,$build,$dist | Out-Null
$bep = Get-Dependency 'bepinex.zip' 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.4/BepInEx_win_x64_5.4.23.4.zip' 'F881201B79DA03E513BF97CDF39607FFA7F9E0D31A519B1AEECA8EB60F8309E7'
$unity = Get-Dependency 'unity.zip' 'https://unity.bepinex.dev/libraries/6000.0.50.zip' 'CA217058F1F905E803D297D9B93815678D1FC3FB16F48666AFE7ED52ACBB2950'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$refs = @(('/r:' + (Join-Path $bep 'BepInEx/core/BepInEx.dll')), ('/r:' + (Join-Path $bep 'BepInEx/core/0Harmony.dll')), ('/r:' + (Join-Path $framework 'netstandard.dll')))
foreach ($module in @('UnityEngine','UnityEngine.CoreModule','UnityEngine.Physics2DModule','UnityEngine.InputLegacyModule','UnityEngine.IMGUIModule','UnityEngine.TextRenderingModule')) {
    $refs += '/r:' + (Join-Path $unity "$module.dll")
}
$constants = Join-Path $build 'BuildInfo.g.cs'
"namespace JokesMod { internal static class BuildInfo { internal const string Version = ""$version""; } }" | Set-Content -LiteralPath $constants -Encoding ascii
$dll = Join-Path $dist 'Jokes.dll'
$sources = @(Get-ChildItem -LiteralPath 'src' -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
& $csc /nologo /codepage:65001 /langversion:5 /optimize+ /nowarn:1684 /target:library "/out:$dll" @refs $constants @sources
if ($LASTEXITCODE) { throw 'Jokes compilation failed.' }

$tests = Join-Path $build 'TestSceneAsset.exe'
& $csc /nologo /langversion:5 "/out:$tests" (Join-Path $PSScriptRoot 'src/SceneAsset.cs') (Join-Path $PSScriptRoot 'tests/TestSceneAsset.cs')
if ($LASTEXITCODE) { throw 'Test compilation failed.' }
& $tests
if ($LASTEXITCODE) { throw 'Scene asset tests failed.' }
$drawTests = Join-Path $build 'TestFishingDrawPolicy.exe'
& $csc /nologo /langversion:5 "/out:$drawTests" (Join-Path $PSScriptRoot 'src/FishingDrawPolicy.cs') (Join-Path $PSScriptRoot 'tests/TestFishingDrawPolicy.cs')
if ($LASTEXITCODE) { throw 'Fishing draw test compilation failed.' }
& $drawTests
if ($LASTEXITCODE) { throw 'Fishing draw tests failed.' }
$bossTests = Join-Path $build 'TestBossCatalog.exe'
& $csc /nologo /langversion:5 /codepage:65001 "/out:$bossTests" (Join-Path $PSScriptRoot 'src/FishingBossCatalog.cs') (Join-Path $PSScriptRoot 'src/FishingEnemyCatalog.cs') (Join-Path $PSScriptRoot 'tests/TestBossCatalog.cs')
if ($LASTEXITCODE) { throw 'Boss catalog test compilation failed.' }
& $bossTests
if ($LASTEXITCODE) { throw 'Boss catalog tests failed.' }
$regionTests = Join-Path $build 'TestFishingRegions.exe'
& $csc /nologo /langversion:5 /codepage:65001 "/out:$regionTests" (Join-Path $PSScriptRoot 'src/FishingRegionCatalog.cs') (Join-Path $PSScriptRoot 'src/FishingRegionData.cs') (Join-Path $PSScriptRoot 'src/FishingBossCatalog.cs') (Join-Path $PSScriptRoot 'src/FishingEnemyCatalog.cs') (Join-Path $PSScriptRoot 'tests/TestFishingRegions.cs')
if ($LASTEXITCODE) { throw 'Fishing region test compilation failed.' }
& $regionTests
if ($LASTEXITCODE) { throw 'Fishing region tests failed.' }
$doctorTests = Join-Path $build 'TestDoctorQuestReset.exe'
& $csc /nologo /langversion:5 /codepage:65001 /nowarn:1684 "/out:$doctorTests" @refs (Join-Path $PSScriptRoot 'src/DoctorQuestReset.cs') (Join-Path $PSScriptRoot 'src/DoctorDialogueResetData.cs') (Join-Path $PSScriptRoot 'tests/TestDoctorQuestReset.cs')
if ($LASTEXITCODE) { throw 'Doctor quest reset test compilation failed.' }
& $doctorTests
if ($LASTEXITCODE) { throw 'Doctor quest reset tests failed.' }
$frostDir = Join-Path $build 'frost-layout'
New-Item -ItemType Directory -Force -Path $frostDir | Out-Null
Copy-Item (Join-Path $bep 'BepInEx/core/*.dll') $frostDir -Force
$frostTests = Join-Path $frostDir 'TestFrostLayout.exe'
& $csc /nologo /langversion:5 "/out:$frostTests" ("/r:" + (Join-Path $frostDir '0Harmony.dll')) ("/r:" + (Join-Path $framework 'netstandard.dll')) (Join-Path $PSScriptRoot 'src/FrostDebuff.cs') (Join-Path $PSScriptRoot 'tests/TestFrostLayout.cs')
if ($LASTEXITCODE) { throw 'Frost layout test compilation failed.' }
& $frostTests
if ($LASTEXITCODE) { throw 'Frost layout tests failed.' }
Invoke-Python @('tools/package.py', $dll, $version, (Join-Path $dist "Silksong_Jokes-$version.zip"))
