# DefenderTray 변경 내역 / Changelog

한국어 내역 다음에 영어(English) 내역이 있습니다. English follows the Korean section.

## 1.5.0 (2026-12-09)

- **다른 백신 감지**: V3 등 다른 백신이 주 백신이라 Defender가 수동 모드이거나 멈춰 있으면 아이콘이 회색이 되고, 상태 줄에 "다른 백신 사용 중 (백신 이름)"을 보여 줍니다. 이때는 켜기 메뉴가 꺼집니다.
- **격리 항목 창**
  - **목록에 없는 항목 지우기**: 격리 파일은 이미 없고 탐지 기록만 남은 "격리 목록에 없음" 항목을 이 창에서 지웁니다. Defender 기록 자체는 지우지 않습니다.
  - **보호 기록 보관 기간** 설정(`ScanPurgeItemsAfterDelay`, Windows 기본 15일)을 추가했습니다. 이 기간이 지나면 Windows가 보호 기록을 지웁니다.
  - "자동 삭제 예정"을 "날짜 이후"로 표시합니다. 실제 삭제는 그 날짜 뒤 Windows 자동 유지 관리 때 이루어집니다.
  - **지금 정리**: 삭제 예정일이 지났는데 남은 항목이 있으면 `Windows Defender Cleanup` 작업을 바로 실행합니다.

## 1.4.0 (2026-12-06)

- **검사 진행 창**: 드라이브·폴더 검사와 "지금 검사"(빠른·전체)를 하면 진행 창이 뜹니다.
  - 진행률(Defender 추정값), 검사한 파일 수, 지금 검사 중인 파일, 발견된 위협 수, 경과 시간을 보여 줍니다.
  - **검사 취소** 버튼이 있습니다. 창을 닫아도 검사는 계속되고, 끝나면 알려 줍니다.
- **발견된 위협 목록**: 검사 중 발견한 파일을 창 아래 목록에 바로 보여 줍니다.
  - 검사가 끝나면 Defender 기본 동작(격리 등)으로 자동 치료하고, 위협 이름과 처리 결과(격리됨 등)를 목록에 채웁니다.
  - 목록에서 **파일 위치 열기**, **격리 항목 열기(복원)**를 할 수 있습니다. 활동 기록에도 남습니다.
- 격리 항목 창의 **Windows 보안 보호 기록** 버튼이 Windows 보안 홈이 아니라 보호 기록을 바로 엽니다.
- 설치판에 이 변경 내역(`CHANGELOG.md`)을 넣고, 설치 마지막 화면에서 **변경 내역 보기**를 고를 수 있습니다.

## 1.3.1 (2026-11-30)

- **앱 자동 업데이트**: 하루 한 번 GitHub Releases에서 새 버전을 확인하고 알립니다.
  - 알림이나 메뉴 맨 위 **⬆ 새 버전 … 설치**를 누르면 내려받아 조용히 설치하고 다시 실행합니다. 포터블판은 내려받기 페이지를 엽니다.
  - 개발자의 개인 키로 서명한 `SHA256SUMS.txt.sig`가 앱에 든 공개 키로 확인되고 설치판 해시가 맞을 때만 설치합니다.
  - **설정 → 업데이트 자동 확인**으로 끌 수 있습니다 (기본 켜짐).

## 1.3.0 (2026-11-30)

- **공격 표면 감소(ASR) 규칙** 관리 창, **권장 설정 (USB 바이러스 대비)**, 처음 실행할 때 권장 규칙 2개를 감사 모드로 넣기, 차단·감사 알림, 외부 변경 알림과 되돌리기.
- **비정상 종료 알림**: 메뉴의 "종료"나 Windows 종료가 아닌 방법으로 꺼지면 다음 실행 때 알립니다.
- **종료 보호**: 프로세스 권한에서 종료·코드 주입 권한을 뺍니다. 디버그 권한을 쓰는 도구(`taskkill /f` 등)는 막지 못합니다.

## 1.2.1 (2026-11-30)

- 설치 프로그램이 **정책 레지스트리**에 직접 써 넣은 제외를 감지하고, "외부에서 추가한 제외 삭제"로 지웁니다.
- 트레이 메뉴 맨 위와 트레이 아이콘 마우스오버에 현재 버전을 표시합니다.
- **외부 변경 되돌리기 → gpedit로 추가한 제외도 삭제** (기본 꺼짐).

## 1.2.0 (2026-11-22)

- **보호 업데이트**: 보안 인텔리전스 버전과 마지막 업데이트 시각 표시, **보호 업데이트 확인**, **오래된 보호 업데이트 경고**.

## 1.1.2 (2026-11-22)

- 트레이 메뉴 **설정**에서 "프로그램 제거" 항목을 뺐습니다. 제거는 **설정 → 앱** 또는 시작 메뉴에서 합니다.

## 1.1.1 (2026-11-22)

- 첫 공개 버전. 이름을 **DefenderTray**로 정리했습니다.
- 실시간 보호 켜기/끄기(시간 지정 끄기 포함), 검사 제외 관리(실시간만 제외 포함), SmartScreen, 예약 검사 설정, 격리 항목 복원, 외부 변경 감시·알림·되돌리기, 새 드라이브 검사 제안, 한국어/영어 화면.

---

# English

## 1.5.0 (2026-12-09)

- **Another antivirus detected**: when another antivirus is primary and Defender is in passive mode or stopped, the icon turns gray, the status line says "another antivirus in use (name)", and the turn-on item is disabled.
- **Quarantine window**
  - **Clear items not in quarantine**: removes "Not in quarantine" rows (the file is gone, only the detection record remains) from this window. Defender's own records are not deleted.
  - New **Protection history retention** setting (`ScanPurgeItemsAfterDelay`, Windows default 15 days). Windows deletes Protection history after this period.
  - "Auto delete" now shows "after <date>". Items are actually deleted during Windows automatic maintenance after that date.
  - **Clean up now**: if items past their deletion date remain, runs the `Windows Defender Cleanup` task immediately.

## 1.4.0 (2026-12-06)

- **Scan progress window**: drive and folder scans and "Scan now" (quick/full) open a progress window.
  - It shows progress (Defender's estimate), files scanned, the file being scanned, threats found and elapsed time.
  - It has a **Cancel scan** button. Closing the window does not stop the scan; you're notified when it finishes.
- **List of threats found**: files found during the scan appear in a list at the bottom of the window right away.
  - After the scan they are remediated automatically with Defender's default action (quarantine, etc.), and the list shows the threat name and result (Quarantined, etc.).
  - From the list you can **Open file location** or **Open quarantine (restore)**. Results are also written to the activity log.
- The **Windows Security protection history** button in the Quarantine window now opens Protection history directly instead of the Windows Security home page.
- The installer now includes this changelog (`CHANGELOG.md`), and the last setup page offers **View changelog**.

## 1.3.1 (2026-11-30)

- **Automatic app updates**: checks GitHub Releases for a new version once a day and notifies you.
  - Click the notification or **⬆ Install new version …** at the top of the menu to download, install silently and restart the app. The portable edition opens the download page.
  - Installs only when `SHA256SUMS.txt.sig`, signed with the developer's private key, verifies against the public key built into the app and the installer hash matches.
  - Turn it off with **Settings → Check for app updates automatically** (on by default).

## 1.3.0 (2026-11-30)

- **Attack surface reduction (ASR) rules** window, **Recommended (USB malware)** preset, the two recommended rules added in Audit mode on first run, block/audit notifications, external-change notices and revert.
- **Abnormal exit notice**: if the app stops by any means other than its "Exit" menu or a Windows shutdown, the next start reports it.
- **Termination protection**: removes terminate and code-injection rights from the process ACL. Tools that use the debug privilege (`taskkill /f`, etc.) can still end it.

## 1.2.1 (2026-11-30)

- Detects exclusions that installers write straight into the **policy registry**, and removes them with "Remove exclusions added elsewhere".
- The current version is shown at the top of the tray menu and when hovering over the tray icon.
- **Revert external changes → Also remove exclusions added via gpedit** (off by default).

## 1.2.0 (2026-11-22)

- **Protection updates**: security intelligence version and last update time, **Check for protection updates**, **Out-of-date update warning**.

## 1.1.2 (2026-11-22)

- Removed "Uninstall" from the tray **Settings** menu. Uninstall from **Settings → Apps** or the Start menu.

## 1.1.1 (2026-11-22)

- First public release. The name is now simply **DefenderTray**.
- Real-time protection on/off (including timed off), exclusions (including real-time-only scope), SmartScreen, scheduled scan settings, quarantine restore, external-change watch/notifications/revert, new-drive scan suggestion, English/Korean UI.
