<#
.SYNOPSIS
  DEFLATE Custom Chart 모드 릴리즈 스크립트 (게임이 설치된 PC에서 실행 — 빌드에 게임 interop DLL이 필요).

.DESCRIPTION
  1) 버전 일치 확인: DeflateMod.Version = CHANGELOG.md 최상단 ## [버전] = AssemblyInfo AssemblyVersion(앞 3자리)
     + 문서 현행 마커·감사 기록 (python tools/bump_version.py --check; 버전 올리기는 python tools/bump_version.py x.y.z)
  2) dotnet test (tests/, 게임 불필요) → python unittest (tools/) → check_docs.py(문서 링크) → check_hook_targets.py → SignatureDumper 빌드 → dotnet build -c Release (경고 0 / 오류 0이어야 통과)
  3) dist\DEFLATE custom chart.dll 복사 + SHA256 + 릴리즈 노트 초안 생성
     (dist\의 이전 버전 release-notes-v*.md는 지운다 — 매 릴리스마다 손으로 지우던 것)
  -Publish: gh 설치·로그인, main이 origin/main과 같고 작업 트리가 깨끗한지, 태그·릴리스가 로컬/원격에 없는지 확인
            → 태그 v<버전> 푸시 → gh release create (DLL 직접 업로드) → (remote 'local'이 있으면) 백업 미러에 main·태그 푸시
            (태그 푸시 후 gh release create만 실패했다면: gh release create v<버전> "dist\DEFLATE custom chart.dll" --notes-file dist\release-notes-v<버전>.md)

.EXAMPLE
  .\tools\release.ps1
  .\tools\release.ps1 -Publish
  .\tools\release.ps1 -GameDir "D:\SteamLibrary\steamapps\common\DEFLATE\"
#>
param(
    [switch]$Publish,
    [string]$GameDir = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$proj = Join-Path $root "DEFLATE custom chart\DEFLATE custom chart.csproj"
$modCs = Join-Path $root "DEFLATE custom chart\Core\DeflateMod.cs"
$asmInfo = Join-Path $root "DEFLATE custom chart\Properties\AssemblyInfo.cs"
$changelog = Join-Path $root "CHANGELOG.md"

# 네이티브 명령의 stderr 줄은 PS 5.1에서 ErrorRecord로 감싸지고, 빈 줄은 "System.Management.Automation.RemoteException"으로
# 찍힌다(unittest 출력 사이에 보이던 줄). 메시지 문자열로 풀어서 출력한다.
function ConvertTo-OutputLine {
    process {
        if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.Exception.Message } else { "$_" }
    }
}

# ── 1. 버전 일치 ──
$modVer = ([regex]::Match((Get-Content $modCs -Raw), 'const string Version = "([0-9.]+)"')).Groups[1].Value
$logVer = ([regex]::Match((Get-Content $changelog -Raw), '(?m)^## \[([0-9.]+)\]')).Groups[1].Value
$asmVer = ([regex]::Match((Get-Content $asmInfo -Raw), 'AssemblyVersion\("([0-9]+\.[0-9]+\.[0-9]+)')).Groups[1].Value
$fileVer = ([regex]::Match((Get-Content $asmInfo -Raw), 'AssemblyFileVersion\("([0-9]+\.[0-9]+\.[0-9]+)')).Groups[1].Value
if (-not $modVer -or $modVer -ne $logVer -or $modVer -ne $asmVer -or $modVer -ne $fileVer) {
    throw "버전 불일치: DeflateMod.Version=$modVer, CHANGELOG=$logVer, AssemblyVersion=$asmVer, AssemblyFileVersion=$fileVer"
}
$tag = "v$modVer"
Write-Host "버전 $modVer 확인 (DeflateMod / CHANGELOG / AssemblyInfo 일치)"

# 문서 현행 마커(AGENTS.md / docs/README.md / CUSTOM_CHART_FOUNDATION.md)와 audit-history.md 마지막 감사 기록까지 같은 버전인지
# 느린 dotnet test 전에 빠르게 실패시킨다 (같은 검사가 tools/test_bump_version.py로 CI에서도 돈다).
$pyVersionCheck = Get-Command python -ErrorAction SilentlyContinue
if ($pyVersionCheck) {
    # Write-Host로 흘려 출력 순서를 다른 단계와 맞춘다(직접 쓰면 버퍼링 때문에 스크립트 끝에 찍혔다).
    # stderr 줄이 Stop 예외가 되지 않도록 이 호출만 Continue로 두고 종료 코드로 판정한다(2b와 같은 이유).
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & $pyVersionCheck.Source (Join-Path $root "tools\bump_version.py") --check 2>&1 | ConvertTo-OutputLine | Write-Host
    $versionCheckExit = $LASTEXITCODE
    $ErrorActionPreference = $prevEap
    if ($versionCheckExit -ne 0) { throw "버전 표기/문서 마커 불일치 (python tools/bump_version.py --check)" }
}

# ── 2a. 오프라인 단위 테스트 (게임 불필요, CI와 같은 테스트) ──
$testProj = Join-Path $root "tests\DEFLATE.CustomChart.Tests\DEFLATE.CustomChart.Tests.csproj"
$testOut = & dotnet test $testProj -c Release -nologo 2>&1
$testOut | Write-Host
if ($LASTEXITCODE -ne 0) { throw "단위 테스트 실패" }

# ── 2b. 훅 검증 도구 단위 테스트 & 시그니처 대조 ──
$decompiledDir = Join-Path $root "Decompiled"
$pythonCmd = Get-Command python -ErrorAction SilentlyContinue
if ($pythonCmd) {
    # unittest는 진행/요약 결과를 stderr로 출력하므로 PS 5.1에서 ErrorActionPreference=Stop 예외로 취급되지 않도록 Continue 구간에서 종료 코드만 판정
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $pyTestOut = & $pythonCmd.Source -m unittest discover -s (Join-Path $root "tools") -p "test_*.py" 2>&1 | ConvertTo-OutputLine
    $pyTestExit = $LASTEXITCODE
    $ErrorActionPreference = $prevEap
    $pyTestOut | Write-Host
    if ($pyTestExit -ne 0) { throw "Python 툴링 단위 테스트 실패" }

    # 문서 상대 링크·앵커 검사 (docs/handover 분리 이후 반복된 링크 깨짐 방지)
    $docsOut = & $pythonCmd.Source (Join-Path $root "tools\check_docs.py") 2>&1
    $docsOut | Write-Host
    if ($LASTEXITCODE -ne 0) { throw "문서 링크 검사 실패 (python tools/check_docs.py)" }

    if (Test-Path $decompiledDir) {
        $hookCheckOut = & $pythonCmd.Source (Join-Path $root "tools\check_hook_targets.py") 2>&1
        $hookCheckOut | Write-Host
        if ($LASTEXITCODE -ne 0) { throw "훅 대상 시그니처 대조 실패 (check_hook_targets.py)" }
    }
}

# ── 2c. SignatureDumper 빌드 검증 (멀티타깃 경고 0 / 오류 0) ──
$dumperProj = Join-Path $root "SignatureDumper\SignatureDumper.csproj"
if (Test-Path $dumperProj) {
    $dumperOut = & dotnet build $dumperProj -c Release -nologo -warnaserror 2>&1
    $dumperOut | Write-Host
    if ($LASTEXITCODE -ne 0) { throw "SignatureDumper 빌드 실패" }
}

# ── 2. 빌드 ──
# -warnaserror: docs/handover/dead-ends.md §5-7 원칙(경고 0 / 오류 0)을 릴리즈 관문으로 강제
$buildArgs = @("build", $proj, "-c", "Release", "-nologo", "-warnaserror")
if ($GameDir) { $buildArgs += "-p:GameDir=$GameDir" }
$buildOut = & dotnet @buildArgs 2>&1
$buildOut | Write-Host
if ($LASTEXITCODE -ne 0) { throw "빌드 실패" }
$dll = Join-Path $root "DEFLATE custom chart\bin\Release\net6.0\DEFLATE custom chart.dll"
if (-not (Test-Path $dll)) { throw "DLL을 찾을 수 없습니다: $dll" }

# ── 3. DLL + 노트 ──
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$distDll = Join-Path $dist "DEFLATE custom chart.dll"
Copy-Item -Path $dll -Destination $distDll -Force
$dllSha = (Get-FileHash $distDll -Algorithm SHA256).Hash.ToLower()

$section = [regex]::Match((Get-Content $changelog -Raw), "(?ms)^## \[$([regex]::Escape($modVer))\][^\n]*\n(.*?)(?=^## \[|\z)").Groups[1].Value.Trim()
$notes = @"
$section

## 설치
1. DEFLATE에 MelonLoader **0.7.3** 이상을 설치하고 게임을 한 번 실행합니다.
2. 첨부된 ``DEFLATE custom chart.dll``을 ``<게임 폴더>\Mods\``에 넣습니다.
3. 커스텀 곡을 ``<게임 폴더>\hwa\``에 넣습니다(README 참고). 게임은 Steam으로 실행하세요.
4. ``MelonLoader\Latest.log``에서 ``[GameCompat] … → 일치``와 ``[SafePatcher] … 실패 0``을 확인하세요.

## SHA256
- ``DEFLATE custom chart.dll``: ``$dllSha`` (``Latest.log``의 ``SHA256 Hash:``와 비교)
"@
$notesFile = Join-Path $dist "release-notes-$tag.md"
# BOM 없이 쓴다: PS 5.1의 Set-Content -Encoding utf8은 BOM을 붙이고, gh가 그대로 올려 릴리스 본문이 U+FEFF로
# 시작했다(v1.3.0 본문에서 확인 — 첫 줄이 제목(###)이면 제목으로 렌더링되지 않는다).
[System.IO.File]::WriteAllText($notesFile, $notes, (New-Object System.Text.UTF8Encoding($false)))
# 이전 버전 노트 초안 정리 (dist/는 gitignore 대상이라 쌓이기만 했다)
Get-ChildItem -Path $dist -Filter "release-notes-v*.md" |
    Where-Object { $_.Name -ne "release-notes-$tag.md" } |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force; Write-Host "정리: $($_.Name)" }
Write-Host "생성: $distDll"
Write-Host "생성: $notesFile"

if (-not $Publish) { return }

# ── 4. 게시 ──
# git/gh는 정상 진행 메시지("From https://…", "To https://…")를 stderr로 쓴다. Windows PowerShell 5.1에서
# ErrorActionPreference=Stop이면 그 stderr 줄이 종료 오류가 되어 게시가 중간에 멈추므로(2026-11-23 v1.1.2 릴리즈 때 발생),
# 이 구간은 Continue로 두고 성공 여부는 종료 코드로만 판정한다.
$ErrorActionPreference = "Continue"
function Invoke-Native([string]$what, [scriptblock]$cmd) {
    & $cmd 2>&1 | ConvertTo-OutputLine | Write-Host
    if ($LASTEXITCODE -ne 0) { throw "$what 실패 (종료 코드 $LASTEXITCODE)" }
}

# 태그를 푸시한 뒤에 gh가 없거나 로그아웃 상태로 드러나면 "태그만 있고 릴리스는 없는" 반쪽 상태가 남는다.
# 되돌릴 수 없는 단계(태그 푸시) 전에 gh를 먼저 확인한다.
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw "gh(GitHub CLI)가 없습니다. 설치 후 gh auth login을 하세요." }
Invoke-Native "gh auth status" { gh auth status }

Invoke-Native "git fetch" { git fetch origin main }
$branch = (git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne "main") { throw "main 브랜치에서 실행하세요 (현재 $branch)" }
if ((git rev-parse HEAD).Trim() -ne (git rev-parse origin/main).Trim()) { throw "main이 origin/main과 다릅니다. pull/push 후 다시 실행하세요." }
if (git status --porcelain --untracked-files=no) { throw "작업 트리가 깨끗하지 않습니다." }
if (git tag --list $tag) { throw "태그 $tag 가 이미 있습니다. 세 곳의 버전을 먼저 올리세요." }
if (git ls-remote --tags origin "refs/tags/$tag") { throw "원격에 태그 $tag 가 이미 있습니다(다른 PC에서 게시됨?). 버전을 올리세요." }
gh release view $tag 2>&1 | Out-Null
if ($LASTEXITCODE -eq 0) { throw "GitHub 릴리스 $tag 가 이미 있습니다." }

Invoke-Native "git tag" { git tag -a $tag -m "DEFLATE Custom Chart $tag" }
Invoke-Native "git push (태그)" { git push origin $tag }
Invoke-Native "gh release create" { gh release create $tag $distDll --title "DEFLATE Custom Chart $tag" --notes-file $notesFile }
Write-Host "게시 완료: $tag"

# 로컬 백업 미러(remote 'local', 있을 때만)에도 main과 태그를 올린다. 예전에는 origin에만 올라가 미러가
# 릴리스 태그·커밋을 놓쳤다(v1.3.0 태그 누락, 2026-12-17 확인). 게시는 이미 끝났으므로 실패해도 경고만 한다.
if ((git remote) -contains "local") {
    git push local main $tag 2>&1 | ConvertTo-OutputLine | Write-Host
    if ($LASTEXITCODE -ne 0) { Write-Warning "로컬 미러(local) 푸시 실패 — 나중에 'git push local main $tag'로 맞추세요." }
}
