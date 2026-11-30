# 릴리스 서명: GitHub 릴리스의 SHA256SUMS.txt에 개인 키로 서명해 SHA256SUMS.txt.sig를 올린다.
# 앱의 자동 업데이트는 이 서명이 앱에 들어 있는 공개 키(src/Updater.cs)로 확인될 때만 설치한다.
#
#   처음 한 번:  powershell -ExecutionPolicy Bypass -File tools\sign-release.ps1 -NewKey
#                → 개인 키를 만들고, 공개 키를 src\Updater.cs에 넣는다. 개인 키는 꼭 오프라인으로 백업할 것
#                  (잃어버리면 기존 사용자는 자동 업데이트를 받을 수 없고 직접 설치해야 함)
#   릴리스마다:  GitHub Actions가 릴리스를 올린 뒤
#                powershell -ExecutionPolicy Bypass -File tools\sign-release.ps1 -Tag v1.4.0
#
# 개인 키는 저장소·동기화 폴더 밖(%APPDATA%\DefenderTray-release)에 둔다. 절대 커밋하지 말 것.
param([string]$Tag, [switch]$NewKey, [string]$KeyPath = "$env:APPDATA\DefenderTray-release\signing-key.xml")

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$repo = 'Zerojinny/DefenderTray'

if ($NewKey) {
    if (Test-Path $KeyPath) { throw "이미 키가 있습니다: $KeyPath (덮어쓰면 기존 사용자의 자동 업데이트가 끊깁니다)" }
    New-Item -ItemType Directory -Force (Split-Path $KeyPath) | Out-Null
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072
    try {
        [IO.File]::WriteAllText($KeyPath, $rsa.ToXmlString($true))
        $pub = $rsa.ToXmlString($false)
    } finally { $rsa.Dispose() }
    # 현재 사용자만 읽을 수 있게
    icacls (Split-Path $KeyPath) /inheritance:r /grant:r "${env:USERNAME}:(OI)(CI)F" | Out-Null
    $src = Join-Path $root 'src\Updater.cs'
    $text = [IO.File]::ReadAllText($src)
    $text = [regex]::Replace($text, 'const string PublicKey = "[^"]*";', 'const string PublicKey = "' + $pub + '";')
    [IO.File]::WriteAllText($src, $text, (New-Object Text.UTF8Encoding $false))
    Write-Host "개인 키: $KeyPath  ← 오프라인으로 백업하세요"
    Write-Host "공개 키를 src\Updater.cs에 넣었습니다."
    return
}

if (-not $Tag) { throw '-Tag v1.2.3 을 지정하세요' }
if (-not (Test-Path $KeyPath)) { throw "개인 키가 없습니다: $KeyPath" }

$work = Join-Path ([IO.Path]::GetTempPath()) ("dt-sign-" + [guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
try {
    gh release download $Tag -R $repo -p SHA256SUMS.txt -D $work
    if ($LASTEXITCODE -ne 0) { throw "릴리스 $Tag 의 SHA256SUMS.txt를 받지 못했습니다" }
    $sums = [IO.File]::ReadAllBytes("$work\SHA256SUMS.txt")
    Write-Host "서명할 내용 (릴리스 파일이 맞는지 확인하세요):"
    Write-Host ([Text.Encoding]::UTF8.GetString($sums))

    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
    try {
        $rsa.FromXmlString([IO.File]::ReadAllText($KeyPath))
        $sig = $rsa.SignData($sums, 'SHA256')
        if (-not $rsa.VerifyData($sums, 'SHA256', $sig)) { throw '서명 확인 실패' }
    } finally { $rsa.Dispose() }
    [IO.File]::WriteAllText("$work\SHA256SUMS.txt.sig", [Convert]::ToBase64String($sig))
    gh release upload $Tag "$work\SHA256SUMS.txt.sig" -R $repo --clobber
    if ($LASTEXITCODE -ne 0) { throw '서명 파일을 올리지 못했습니다' }
    Write-Host "$Tag 에 SHA256SUMS.txt.sig를 올렸습니다."
} finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
