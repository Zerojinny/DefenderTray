**한국어** · [English](#english)

**DefenderTray** — Microsoft Defender용 트레이 도구입니다. **Microsoft와 관련 없는 개인 프로젝트입니다.**

## 이번 버전 (1.5.1)

안정화 릴리스입니다.

- **시간 지정 끄기 다시 켜기 실패 시 재시도**: 예약 시각에 실시간 보호·SmartScreen을 다시 켜지 못하면 예약을 지우지 않고 5분마다 다시 시도합니다. 전에는 한 번 실패하면 예약이 사라져 꺼진 채로 남을 수 있었습니다. 재부팅 뒤에도 예약은 유지됩니다.
- **다른 백신 판정 정확도**: Defender가 수동 모드·EDR 차단 모드라고 알려 줄 때, 또는 Defender 상태를 읽지 못하는데 켜진 다른 백신이 있을 때만 "다른 백신 사용 중"으로 표시하고 모드도 함께 보여 줍니다. 보안 센터에 이름만 남은 꺼진 백신은 무시합니다.
- **격리 항목 창**
  - 실제 격리 목록과 경로를 통째로 비교합니다. 전에는 `test.exe`가 `test.exe.bak`와 섞일 수 있었습니다.
  - 실제 격리 목록을 읽지 못하면 요약 줄에 주황색으로 알리고, 숨긴 항목 정보를 잃지 않습니다 (전에는 숨김이 풀리고 기록이 지워졌음).
  - "목록에 없는 항목 지우기"를 **숨기기**로 바꾸고 확인 창 없이 바로 숨깁니다. **숨긴 항목 다시 보기**로 되돌립니다.
  - **지금 정리**는 30초 뒤 목록을 다시 읽어 지워진 개수와 남은 개수를 요약 줄에 보여 줍니다. 실패도 알림창 대신 요약 줄에 빨간색으로 보여 줍니다.
  - 자동 삭제·보호 기록 보관 기간 설명을 확인된 내용에 맞게 고쳤습니다.
- 1.3.1 이상을 쓰고 있으면 앱 자동 업데이트로 이 버전을 받을 수 있습니다.
- (1.5.0) **다른 백신 감지**: V3 등 다른 백신이 주 백신이라 Defender가 수동 모드이거나 멈춰 있으면 아이콘이 회색이 되고, 상태 줄에 "다른 백신 사용 중 (백신 이름)"을 보여 줍니다. 이때는 켜기 메뉴가 꺼집니다.
- (1.5.0) **격리 항목 창**
  - **목록에 없는 항목 지우기**: 격리 파일은 이미 없고 탐지 기록만 남은 "격리 목록에 없음" 항목을 이 창에서 지웁니다. Defender 기록 자체는 지우지 않습니다.
  - **보호 기록 보관 기간** 설정(`ScanPurgeItemsAfterDelay`, Windows 기본 15일)을 추가했습니다. 이 기간이 지나면 Windows가 보호 기록을 지웁니다.
  - "자동 삭제 예정"을 "날짜 이후"로 표시합니다. 실제 삭제는 그 날짜 뒤 Windows 자동 유지 관리(PC 유휴·전원 연결) 때 이루어집니다.
  - **지금 정리**: 삭제 예정일이 지났는데 남은 항목이 있으면 `Windows Defender Cleanup` 작업을 바로 실행합니다.
- (1.4.0) **검사 진행 창**: 드라이브·폴더 검사와 "지금 검사"(빠른·전체)를 하면 진행 창이 뜹니다.
  - 진행률(Defender 추정값), 검사한 파일 수, 지금 검사 중인 파일, 발견된 위협 수, 경과 시간을 보여 주고 **검사 취소**를 할 수 있습니다.
  - 창을 닫아도 검사는 계속되고, 끝나면 알려 줍니다.
- (1.4.0) **발견된 위협 목록**: 검사 중 발견한 파일을 창 아래 목록에 보여 줍니다. 검사가 끝나면 Defender 기본 동작(격리 등)으로 자동 치료하고 위협 이름과 처리 결과를 채웁니다. 목록에서 **파일 위치 열기**, **격리 항목 열기(복원)**를 할 수 있습니다.
- (1.4.0) 격리 항목 창의 **Windows 보안 보호 기록** 버튼이 보호 기록을 바로 엽니다 (전에는 Windows 보안 홈).
- (1.4.0) 설치판과 포터블판에 변경 내역 `CHANGELOG.md`를 넣었습니다. 설치 마지막 화면에서 **변경 내역 보기**를 고를 수 있습니다.
- (1.3.1) **앱 자동 업데이트**를 추가했습니다.
  - 하루 한 번 GitHub Releases에서 새 버전을 확인하고 알립니다. 알림이나 메뉴 맨 위 **⬆ 새 버전 … 설치**를 누르면 내려받아 조용히 설치하고 다시 실행합니다. 포터블판은 내려받기 페이지를 엽니다.
  - 개발자의 개인 키로 서명한 `SHA256SUMS.txt.sig`가 앱에 든 공개 키로 확인되고 설치판 해시가 맞을 때만 설치합니다. GitHub 계정이나 릴리스가 변조되어도 가짜 업데이트는 설치되지 않습니다.
  - GitHub API를 쓰지 않고 확인 시각을 흩어서, 여러 PC가 같은 공인 IP를 써도 호출 제한에 걸리지 않습니다.
  - **설정 → 업데이트 자동 확인**으로 끌 수 있습니다 (기본 켜짐). 학교처럼 중앙에서 배포하는 곳은 끄는 것을 권합니다.
  - 1.3.0 이하에는 이 기능이 없으므로 직접 설치해야 합니다.
- (1.3.0) **공격 표면 감소(ASR) 규칙**을 관리합니다.
  - 트레이 메뉴 **공격 표면 감소(ASR) 규칙...** 창에서 규칙 19개마다 관리 안 함 / 끔 / 감사 / 경고 / 차단을 고릅니다. "모두 감사로" 버튼이 있고, 그룹 정책·MDM이 정한 규칙은 바꾸지 않습니다.
  - **권장 설정 (USB 바이러스 대비)**: "USB에서 실행되는 신뢰할 수 없는·서명 없는 프로세스 차단", "복사되거나 위장한 시스템 도구 사용 차단" 규칙과 "외부에서 추가한 제외 삭제", "새 드라이브 연결 시 검사 제안"을 한 번에 켭니다.
  - **처음 실행할 때 권장 규칙 2개를 감사 모드로 넣습니다** (이미 설정된 규칙은 그대로). 감사는 기록만 하므로, 정상 프로그램이 걸리지 않는지 확인한 뒤 차단으로 바꾸세요.
  - 규칙이 막거나 감사로 기록하면 알립니다 (설정 → 알림에서 끌 수 있음).
  - 다른 곳에서 규칙을 바꾸면 외부 변경으로 알리고, **외부 변경 되돌리기 → 외부에서 바꾼 ASR 규칙 되돌리기** (기본 꺼짐)로 되돌립니다.
- (1.3.0) **비정상 종료 알림**: 메뉴의 "종료"나 Windows 종료가 아닌 방법으로 꺼지면 다음 실행 때 알리고 기록에 남깁니다.
- (1.3.0) **종료 보호**: 프로세스 권한에서 종료·코드 주입 권한을 뺍니다. 단, `taskkill /f`, `Stop-Process`, 작업 관리자처럼 관리자 권한에서 디버그 권한을 쓰는 도구는 막지 못합니다. 이런 종료는 비정상 종료 알림으로 드러납니다.
- (1.2.1) 일부 설치 프로그램이 제외를 **정책 레지스트리**(`HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions`)에 직접 써 넣는 경우를 감지합니다. 이때는 Defender 이벤트 로그에 기록이 남지 않아 지금까지 알 수 없었습니다.
  - gpedit·도메인 정책이 아닌 이런 항목은 "외부에서 추가한 제외 삭제"로 지웁니다. gpedit·도메인 정책 항목은 지금처럼 되돌리지 않습니다.
  - 업데이트 후 처음 실행하면 이미 들어 있던 항목도 한 번 알립니다 (도메인 PC 제외).
- (1.2.1) 트레이 메뉴 맨 위와 트레이 아이콘 마우스오버에 현재 버전을 표시합니다.
- (1.2.1) **외부 변경 되돌리기 → gpedit로 추가한 제외도 삭제** (기본 꺼짐): 로컬 그룹 정책(`Registry.pol`)에 새로 들어온 제외도 백업 후 지웁니다. 관리자 권한을 얻은 악성코드가 gpedit 정책으로 제외를 숨기는 경우에 대비합니다. 도메인 PC에서는 동작하지 않습니다.
- (1.2.0) **보호 업데이트** 기능을 추가했습니다.
  - 메뉴 위쪽에 보안 인텔리전스(정의) 버전과 마지막 업데이트 시각을 보여 줍니다. 마우스를 올리면 엔진·플랫폼 버전이 나옵니다.
  - **보호 업데이트 확인**: Windows 보안의 "업데이트 확인"과 같습니다. 백그라운드에서 받고, 끝나면 바뀐 버전 또는 "이미 최신"을 알려 줍니다.
  - **설정 → 오래된 보호 업데이트 경고**: 마지막 업데이트 뒤 1일 / 3일(기본) / 7일이 지나면 하루에 한 번 알리고, 알림을 누르면 바로 업데이트합니다. 끌 수 있습니다.
- (1.1.2) 트레이 메뉴 **설정**에서 "프로그램 제거" 항목을 뺐습니다. 제거는 **설정 → 앱** 또는 시작 메뉴의 "DefenderTray 제거"로 합니다.
- (1.1.1) **이름을 DefenderTray로 정리했습니다.** "Microsoft Defender용 트레이 도구"는 설명으로만 씁니다. Microsoft 상표가 앞에 오면 공식 제품처럼 보일 수 있어서입니다. 실행 파일 이름, 설정·기록 위치는 그대로입니다.
- 주요 기능: 실시간 보호 켜기/끄기(시간 지정 끄기 포함), 검사 제외 관리(실시간만 제외 포함), SmartScreen 켜기/끄기, ASR 규칙, 보호 업데이트 확인, 앱 자동 업데이트, 예약 검사 설정, 격리 항목 복원, 외부 변경 감시·알림·되돌리기, 새 드라이브 검사 제안, 한국어/영어 화면.

## 받을 파일

| 파일 | 설명 |
| --- | --- |
| `DefenderTray-<버전>-setup.exe` | **설치판 (권장).** `C:\Program Files\DefenderTray`에 설치하고 제거 기능을 등록합니다. 설치할 때 'Windows 시작 시 실행', '오른쪽 클릭 메뉴', '시작 메뉴 바로가기', '바탕 화면 아이콘'을 고릅니다. |
| `DefenderTray-<버전>-portable.zip` | **포터블판.** 압축을 풀고 `DefenderTray.exe`를 실행합니다. 설치하지 않습니다. |
| `SHA256SUMS.txt` | 받은 파일이 손상되거나 바뀌지 않았는지 확인하는 해시값 |

- 두 버전 모두 설정은 `HKCU\Software\DefenderTray`, 기록은 `%LOCALAPPDATA%\DefenderTray`에 저장하므로 서로 옮겨도 설정이 이어집니다.
- 포터블판은 일반 사용자도 고칠 수 있는 폴더에 두면, 관리자 권한으로 실행되는 이 앱이 바꿔치기될 수 있습니다. 계속 쓸 PC라면 설치판을 권합니다.
- 관리자 권한이 필요합니다. 변조 방지(Tamper Protection)가 켜져 있으면 실시간 보호를 끌 수 없습니다.
- 아직 **코드 서명이 없어** 처음 실행할 때 SmartScreen 경고("Windows의 PC 보호")가 나올 수 있습니다. "추가 정보 → 실행"을 누르면 됩니다.
- Defender를 끄는 기능이 있어 일부 보안 프로그램이 이 앱을 잠재적으로 원치 않는 앱이나 해킹 도구로 표시할 수 있습니다. 소스는 이 저장소에서 확인할 수 있습니다.
- 사용법은 [README](https://github.com/Zerojinny/DefenderTray#readme)를 참고하세요.

---

<a id="english"></a>
**English**

**DefenderTray** — tray tool for Microsoft Defender. **This is a personal project and is not affiliated with Microsoft.**

## What's new in 1.5.1

This is a stability release.

- **Retry when turning back on fails**: if real-time protection or SmartScreen cannot be turned back on at the scheduled time, the schedule is kept and it retries every 5 minutes. Before, one failure removed the schedule and protection could stay off. The schedule still survives a reboot.
- **More accurate other-antivirus detection**: "another antivirus in use" is shown only when Defender reports passive or EDR block mode, or when Defender cannot be read and another antivirus that is on is registered; the mode is shown too. Antivirus products that are registered but off are ignored.
- **Quarantine window**
  - Paths are compared in full with the actual quarantine list. Before, `test.exe` could be confused with `test.exe.bak`.
  - If the actual quarantine list cannot be read, the summary line says so in orange and hidden items are kept (before, they were unhidden and forgotten).
  - "Clear items not in quarantine" is now **Hide**, without a confirmation dialog. **Show hidden items** brings them back.
  - **Clean up now** re-reads the list after 30 seconds and shows how many items were deleted and how many remain. Failures are shown in red in the summary line instead of a dialog.
  - Wording for automatic deletion and protection history retention now matches what has been verified.
- If you are on 1.3.1 or later, you can get this version through automatic app updates.
- (1.5.0) **Another antivirus detected**: when another antivirus is primary and Defender is in passive mode or stopped, the icon turns gray, the status line says "another antivirus in use (name)", and the turn-on item is disabled.
- (1.5.0) **Quarantine window**
  - **Clear items not in quarantine**: removes "Not in quarantine" rows (the file is gone, only the detection record remains) from this window. Defender's own records are not deleted.
  - New **Protection history retention** setting (`ScanPurgeItemsAfterDelay`, Windows default 15 days). Windows deletes Protection history after this period.
  - "Auto delete" now shows "after <date>". Items are actually deleted during Windows automatic maintenance (PC idle and plugged in) after that date.
  - **Clean up now**: if items past their deletion date remain, runs the `Windows Defender Cleanup` task immediately.
- (1.4.0) **Scan progress window**: drive and folder scans and "Scan now" (quick/full) open a progress window.
  - It shows progress (Defender's estimate), files scanned, the file being scanned, threats found and elapsed time, and has **Cancel scan**.
  - Closing the window does not stop the scan; you're notified when it finishes.
- (1.4.0) **List of threats found**: files found during the scan are listed at the bottom of the window. After the scan they are remediated automatically with Defender's default action (quarantine, etc.), and the list shows the threat name and result. From the list you can **Open file location** or **Open quarantine (restore)**.
- (1.4.0) The **Windows Security protection history** button in the Quarantine window now opens Protection history directly (it used to open the Windows Security home page).
- (1.4.0) The installer and portable edition now include the changelog `CHANGELOG.md`, and the last setup page offers **View changelog**.
- (1.3.1) **Automatic app updates**.
  - Checks GitHub Releases for a new version once a day and notifies you. Click the notification or **⬆ Install new version …** at the top of the menu to download, install silently and restart the app. The portable edition opens the download page.
  - Installs only when `SHA256SUMS.txt.sig`, signed with the developer's private key, verifies against the public key built into the app and the installer hash matches. A tampered GitHub account or release cannot push a fake update.
  - It does not use the GitHub API and spreads out check times, so many PCs behind one public IP do not hit rate limits.
  - Turn it off with **Settings → Check for app updates automatically** (on by default). Turning it off is recommended where the app is deployed centrally, such as schools.
  - 1.3.0 and earlier do not have this feature, so install manually.
- (1.3.0) **Attack surface reduction (ASR) rules** can be managed.
  - The tray **Attack surface reduction (ASR) rules...** window sets each of the 19 rules to Not configured / Off / Audit / Warn / Block. It has an "All to Audit" button and leaves rules set by Group Policy or MDM alone.
  - **Recommended (USB malware)**: turns on the rules "Block untrusted and unsigned processes that run from USB" and "Block use of copied or impersonated system tools", plus "Remove exclusions added elsewhere" and "Suggest a scan for new drives", in one step.
  - **On the first run, the two recommended rules are added in Audit mode** (rules already configured are kept). Audit only logs; check that legitimate programs are not caught, then switch to Block.
  - You are notified when a rule blocks or audits something (can be turned off under Settings → Notifications).
  - Rule changes made elsewhere are reported as external changes and can be set back with **Revert external changes → Restore ASR rules changed elsewhere** (off by default).
- (1.3.0) **Abnormal exit notice**: if the app stops by any means other than its "Exit" menu or a Windows shutdown, the next start reports it and logs it.
- (1.3.0) **Termination protection**: removes terminate and code-injection rights from the process ACL. Tools that use the debug privilege as administrator, such as `taskkill /f`, `Stop-Process` and Task Manager, can still end it; such exits show up in the abnormal exit notice.
- (1.2.1) Detects exclusions that some installers write straight into the **policy registry** (`HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions`). Defender logs no event for these, so they went unnoticed before.
  - Such entries, when not from gpedit or a domain policy, are removed by "Remove exclusions added elsewhere". gpedit and domain policy entries are still never reverted.
  - On the first run after updating, entries already there are reported once (except on domain PCs).
- (1.2.1) The current version is shown at the top of the tray menu and when hovering over the tray icon.
- (1.2.1) **Revert external changes → Also remove exclusions added via gpedit** (off by default): also removes exclusions newly added to local Group Policy (`Registry.pol`), after a backup. Guards against malware with admin rights hiding exclusions in gpedit policy. Does nothing on domain PCs.
- (1.2.0) **Protection updates**:
  - The top of the menu shows the security intelligence version and when it was last updated. Hover over it for the engine and platform versions.
  - **Check for protection updates**: the same as "Check for updates" in Windows Security. It runs in the background and reports the new version, or "Already up to date".
  - **Settings → Out-of-date update warning**: once a day, notifies you when updates are older than 1 day, 3 days (default) or 7 days; click the notification to update right away. Can be turned off.
- (1.1.2) Removed "Uninstall" from the tray **Settings** menu. Uninstall from **Settings → Apps** or the "Uninstall DefenderTray" Start menu shortcut.
- (1.1.1) **The name is now simply DefenderTray.** "Tray tool for Microsoft Defender" is used only as a description, because putting the Microsoft trademark first could make it look like an official product. The executable name and the settings/log locations are unchanged.
- Main features: real-time protection on/off (including timed off), exclusions (including real-time-only scope), SmartScreen on/off, ASR rules, protection update check, automatic app updates, scheduled scan settings, quarantine restore, external-change watch/notifications/revert, new-drive scan suggestion, English/Korean UI.

## Downloads

| File | Description |
| --- | --- |
| `DefenderTray-<version>-setup.exe` | **Installer (recommended).** Installs to `C:\Program Files\DefenderTray` and registers an uninstaller. During setup you choose "start with Windows", "Explorer right-click menu", "Start menu shortcuts" and "desktop icon". |
| `DefenderTray-<version>-portable.zip` | **Portable.** Unzip and run `DefenderTray.exe`; nothing is installed. |
| `SHA256SUMS.txt` | Hashes to verify the downloads |

- Both editions keep settings in `HKCU\Software\DefenderTray` and logs in `%LOCALAPPDATA%\DefenderTray`, so you can switch between them.
- The app runs elevated. A portable copy kept in a folder that standard users can modify could be replaced, so use the installer on PCs where you keep it.
- Administrator rights are required. If Tamper Protection is on, real-time protection cannot be turned off.
- The binaries are **not code-signed yet**, so SmartScreen ("Windows protected your PC") may warn on first run. Click "More info → Run anyway".
- Because it can turn Defender off, some security products may flag it as a potentially unwanted app or hack tool. The full source is in this repository.
- See the [English README](https://github.com/Zerojinny/DefenderTray/blob/main/README.en.md) for details.
