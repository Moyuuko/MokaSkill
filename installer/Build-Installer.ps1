[CmdletBinding()]
param([switch]$SingleFile)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$srcDir = Join-Path $projectRoot 'src'
$runtimeDir = Join-Path $srcDir 'runtime'
$buildDir = Join-Path $PSScriptRoot 'build'
$outputDir = Join-Path $projectRoot 'dist'
$configSource = Join-Path $PSScriptRoot 'MokaSkillConfig.cs'
$configExe = Join-Path $buildDir 'MokaSkillConfig.exe'
$setupScript = Join-Path $PSScriptRoot 'MokaSkillSetup.iss'
$sourceEnv = Join-Path $srcDir 'moka.env'

New-Item -ItemType Directory -Force -Path $buildDir, $outputDir | Out-Null

# 1. Verify version consistency across installer and SKILL modules
$issContent = Get-Content -LiteralPath $setupScript -Raw
$appVerMatch = [regex]::Match($issContent, '(?m)^#define AppVersion "([^"]+)"')
$dispVerMatch = [regex]::Match($issContent, '(?m)^#define AppDisplayVersion "([^"]+)"')
if (-not $appVerMatch.Success -or -not $dispVerMatch.Success) {
    throw 'MokaSkillSetup.iss 缺少 AppVersion 或 AppDisplayVersion。'
}
$expectedVersion = $appVerMatch.Groups[1].Value
if ($dispVerMatch.Groups[1].Value -ne "v$expectedVersion") {
    throw "AppDisplayVersion ($($dispVerMatch.Groups[1].Value)) 与 AppVersion ($expectedVersion) 不一致。"
}

$versionChecks = @(
    (Join-Path $srcDir 'moka_loader.il'),
    (Join-Path $srcDir 'moka_core.il'),
    (Join-Path $srcDir 'align_tools.il'),
    (Join-Path $srcDir 'dp_antipad.il'),
    (Join-Path $srcDir 'moka_copper_corner.il'),
    (Join-Path $srcDir 'pin_swap.il'),
    (Join-Path $srcDir 'stackup_impedance.il'),
    (Join-Path $srcDir 'moka_fabrication.il'),
    (Join-Path $srcDir 'allegro_cleanup.il'),
    (Join-Path $srcDir 'pcb-symbols\mooretronics_symbols.il')
)
foreach ($vf in $versionChecks) {
    $raw = Get-Content -LiteralPath $vf -Raw
    if ($raw -notmatch [regex]::Escape("""$expectedVersion""")) {
        throw "模块版本号未同步为 ${expectedVersion}: $vf"
    }
}
Write-Host "Version check passed (v$expectedVersion)."

# 2. Locate .NET Framework C# compiler
$cscCandidates = @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) {
    throw '找不到 .NET Framework C# 编译器 (csc.exe)。'
}

# 3. Build runtime bridges (MokaStackupBridge.exe & MokaImageBridge.exe) and self-test
$stackupCs = Join-Path $runtimeDir 'MokaStackupBridge.cs'
$stackupExe = Join-Path $runtimeDir 'MokaStackupBridge.exe'
Write-Host 'Building MokaStackupBridge.exe...'
& $csc /nologo /target:exe /optimize+ /reference:System.Xml.dll "/out:$stackupExe" $stackupCs
if ($LASTEXITCODE -ne 0) { throw 'MokaStackupBridge.exe 编译失败。' }

$fabExe = Join-Path $runtimeDir 'MokaFab.exe'
$fabSources = @('MokaStackupBridge.cs','FabData.cs','FabOutput.cs','MokaFab.cs') |
    ForEach-Object { Join-Path $runtimeDir $_ }
Write-Host 'Building MokaFab.exe...'
& $csc /nologo /target:winexe /main:MokaFab /codepage:65001 /optimize+ /reference:System.IO.Compression.dll "/out:$fabExe" @fabSources
if ($LASTEXITCODE -ne 0) { throw 'MokaFab.exe 编译失败。' }

$markExe = Join-Path $runtimeDir 'MokaMark.exe'
$markSource = Join-Path $runtimeDir 'MokaMark.cs'
& $csc /nologo /target:winexe /codepage:65001 /optimize+ "/out:$markExe" $markSource
if ($LASTEXITCODE -ne 0) { throw 'MokaMark.exe build failed.' }

$imageCs = Join-Path $runtimeDir 'MokaImageBridge.cs'
$imageExe = Join-Path $runtimeDir 'MokaImageBridge.exe'
Write-Host 'Building MokaImageBridge.exe...'
& $csc /nologo /target:exe /optimize+ /reference:System.Drawing.dll /reference:System.Xml.dll "/out:$imageExe" $imageCs
if ($LASTEXITCODE -ne 0) { throw 'MokaImageBridge.exe 编译失败。' }

Write-Host 'Running MokaImageBridge self-test...'
$imgSelfTestExe = Join-Path $env:TEMP 'MokaImageBridge-selftest.exe'
$imgSelfTestLog = Join-Path $env:TEMP 'MokaImageBridge-selftest.log'
Copy-Item -LiteralPath $imageExe -Destination $imgSelfTestExe -Force
& $imgSelfTestExe selftest $imgSelfTestLog
$imgExit = $LASTEXITCODE
Remove-Item -LiteralPath $imgSelfTestExe, $imgSelfTestLog -Force -ErrorAction SilentlyContinue
if ($imgExit -ne 0) { throw 'MokaImageBridge.exe 自检失败。' }

# 4. Rebuild Interactive BOM HTML template when Node.js is available
$ibomBuilder = Join-Path $projectRoot 'scripts\build-interactive-bom-template.cjs'
$ibomTemplate = Join-Path $srcDir 'interactive-bom\upstream_template.html'
$nodeCmd = Get-Command node -ErrorAction SilentlyContinue
if ($nodeCmd -and (Test-Path -LiteralPath $ibomBuilder)) {
    Write-Host 'Rebuilding Interactive BOM HTML template...'
    & $nodeCmd.Source $ibomBuilder
    if ($LASTEXITCODE -ne 0) { throw 'Interactive BOM 模板构建失败。' }
} elseif (-not (Test-Path -LiteralPath $ibomTemplate)) {
    throw "缺少预构建的 Interactive BOM 模板：$ibomTemplate"
}

# 5. Build configuration helper and run self-test (including moka.env sync check)
Write-Host 'Building Moka Skill configuration helper...'
& $csc /nologo /target:exe /optimize+ "/out:$configExe" $configSource
if ($LASTEXITCODE -ne 0) { throw 'MokaSkillConfig.exe 编译失败。' }

Write-Host 'Running configuration self-test...'
$selfTestExe = Join-Path $env:TEMP 'MokaSkillConfig-selftest.exe'
Copy-Item -LiteralPath $configExe -Destination $selfTestExe -Force
& $selfTestExe self-test $sourceEnv
$selfTestExit = $LASTEXITCODE
Remove-Item -LiteralPath $selfTestExe -Force -ErrorAction SilentlyContinue
if ($selfTestExit -ne 0) { throw 'MokaSkillConfig.exe 自检失败。' }

if ($SingleFile) {
    & python (Join-Path $PSScriptRoot 'build-single.py')
    if ($LASTEXITCODE -ne 0) { throw 'Single-file installer build failed.' }
    return
}

# 6. Locate Inno Setup and build installer
$isccCandidates = @(
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
)
$iscc = $isccCandidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
if (-not $iscc) {
    $isccCommand = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($isccCommand) { $iscc = $isccCommand.Source }
}
if (-not $iscc) {
    throw '找不到 Inno Setup。请先运行：winget install --id JRSoftware.InnoSetup.7 -e'
}

Write-Host 'Building modern installer...'
& $iscc $setupScript
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup 编译失败。' }

$installer = Join-Path $outputDir ("MokaSkill_Setup_v{0}.exe" -f $expectedVersion)
if (-not (Test-Path -LiteralPath $installer)) { throw "未生成安装程序：$installer" }
Write-Host "Done: $installer"
