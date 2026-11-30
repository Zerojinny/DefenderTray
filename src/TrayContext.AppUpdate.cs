using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DefenderTray
{
    // 앱 자동 업데이트: 하루 한 번 확인 → 알림 → 클릭하면 받아서 검증 후 조용히 설치하고 다시 실행
    partial class TrayContext
    {
        ToolStripMenuItem appUpdateItem, autoUpdateItem;
        UpdateInfo appUpdate;          // 찾은 새 버전 (없으면 null)
        bool appUpdateBusy;
        DateTime nextUpdateCheckUtc;
        static readonly Random jitter = new Random();

        static string AppUpdateTitle { get { return Tr.T("⬆ DefenderTray 새 버전", "⬆ New DefenderTray version"); } }

        void BuildAppUpdateItems()
        {
            appUpdateItem = new ToolStripMenuItem("", null, (s, e) => InstallAppUpdate()) { Visible = false };
            autoUpdateItem = new ToolStripMenuItem(Tr.T("업데이트 자동 확인(&V)", "Check for app updates automatically(&V)"), null, (s, e) => ToggleAutoUpdate())
            {
                Checked = Updater.AutoCheck,
                ToolTipText = Tr.T("하루 한 번 GitHub에서 새 버전을 확인하고 알려 줍니다. 서명이 확인된 설치판만 설치합니다.", "Checks GitHub for a new version once a day and notifies you. Only installers with a valid signature are installed.")
            };
            ScheduleUpdateCheck(false);
        }

        ToolStripMenuItem BuildCheckUpdateNowItem()
        {
            return new ToolStripMenuItem(Tr.T("지금 업데이트 확인(&N)", "Check for app updates now(&N)"), null, (s, e) => StartAppUpdateCheck(true));
        }

        // 다음 확인 시각: 시작 후 5~60분 사이, 마지막 확인에서 하루 + 0~3시간 뒤 (여러 PC가 한꺼번에 묻지 않도록 흩음)
        void ScheduleUpdateCheck(bool justChecked)
        {
            DateTime now = DateTime.UtcNow;
            DateTime last = DateTime.MinValue;
            long ticks;
            if (justChecked) last = now;
            else if (long.TryParse(AppSettings.Get("UpdateLastCheck") ?? "", out ticks)) try { last = new DateTime(ticks, DateTimeKind.Utc); } catch { }
            DateTime soonest = justChecked ? now : now.AddMinutes(5 + jitter.Next(55));
            DateTime daily = last == DateTime.MinValue || last > now ? soonest : last.AddHours(24).AddMinutes(jitter.Next(180));
            nextUpdateCheckUtc = daily > soonest ? daily : soonest;
        }

        // 상태 확인 타이머에서 부름
        void AppUpdateTick()
        {
            if (!Updater.AutoCheck || appUpdateBusy || DateTime.UtcNow < nextUpdateCheckUtc) return;
            StartAppUpdateCheck(false);
        }

        void ToggleAutoUpdate()
        {
            Updater.AutoCheck = !Updater.AutoCheck;
            autoUpdateItem.Checked = Updater.AutoCheck;
            ActivityLog.Write(ActivityLog.Info, Tr.T("설정: 업데이트 자동 확인 ", "Setting: automatic update check ") + (Updater.AutoCheck ? Tr.T("켬", "on") : Tr.T("끔", "off")));
        }

        void StartAppUpdateCheck(bool manual)
        {
            if (appUpdateBusy) return;
            appUpdateBusy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                UpdateInfo found = null;
                Exception error = null;
                try { found = Updater.Check(); } catch (Exception ex) { error = ex; }
                OnUi(() =>
                {
                    appUpdateBusy = false;
                    if (error == null) AppSettings.Set("UpdateLastCheck", DateTime.UtcNow.Ticks.ToString());
                    ScheduleUpdateCheck(error == null);
                    if (error != null && !manual) nextUpdateCheckUtc = DateTime.UtcNow.AddHours(1);   // 네트워크 오류는 1시간 뒤 다시
                    if (error != null)
                    {
                        if (manual) Balloon(5000, AppUpdateTitle, Tr.T("업데이트를 확인하지 못했습니다: ", "Could not check for updates: ") + error.Message, ToolTipIcon.Warning);
                        // 서명 오류는 수동 확인이 아니어도 남김 (변조 의심)
                        if (error.Message.Contains(Tr.T("서명", "signature"))) ActivityLog.Write(ActivityLog.Failed, error.Message);
                        return;
                    }
                    appUpdate = found;
                    appUpdateItem.Visible = found != null;
                    if (found == null)
                    {
                        if (manual) Balloon(3000, AppUpdateTitle, Tr.F("최신 버전입니다 ({0}).", "You have the latest version ({0}).", AppInfo.Version), ToolTipIcon.Info);
                        return;
                    }
                    appUpdateItem.Text = Updater.Installed
                        ? Tr.F("⬆ 새 버전 {0} 설치(&I)", "⬆ &Install new version {0}", found.Version.ToString(3))
                        : Tr.F("⬆ 새 버전 {0} 내려받기 페이지(&I)", "⬆ New version {0} download page(&I)", found.Version.ToString(3));
                    // 자동 확인은 버전마다 한 번만 알림 (메뉴에는 계속 보임)
                    if (manual || AppSettings.Get("UpdateNotified") != found.Tag)
                    {
                        AppSettings.Set("UpdateNotified", found.Tag);
                        Balloon(10000, AppUpdateTitle,
                            Tr.F("{0} → {1}\r\n", "{0} → {1}\r\n", AppInfo.Version, found.Version.ToString(3)) +
                            (Updater.Installed ? Tr.T("클릭하면 설치합니다 (잠깐 꺼졌다 다시 켜짐).", "Click to install (the app restarts briefly).") : Tr.T("클릭하면 내려받기 페이지를 엽니다.", "Click to open the download page.")),
                            ToolTipIcon.Info);
                    }
                });
            });
        }

        void InstallAppUpdate()
        {
            UpdateInfo u = appUpdate;
            if (u == null || appUpdateBusy) return;
            if (!Updater.Installed)
            {
                try { Process.Start(Updater.ReleasesPage); } catch { }
                return;
            }
            appUpdateBusy = true;
            appUpdateItem.Enabled = false;
            appUpdateItem.Text = Tr.T("⬆ 새 버전 내려받는 중...", "⬆ Downloading the new version...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string path = null;
                FileStream lockStream = null;
                Exception error = null;
                try { path = Updater.DownloadSetup(u, out lockStream); } catch (Exception ex) { error = ex; }
                OnUi(() =>
                {
                    appUpdateBusy = false;
                    appUpdateItem.Enabled = true;
                    appUpdateItem.Text = Tr.F("⬆ 새 버전 {0} 설치(&I)", "⬆ &Install new version {0}", u.Version.ToString(3));
                    if (error != null)
                    {
                        ActivityLog.Write(ActivityLog.Failed, Tr.T("업데이트 내려받기 — ", "Update download — ") + error.Message);
                        Balloon(6000, AppUpdateTitle, Tr.T("업데이트하지 못했습니다: ", "Update failed: ") + error.Message, ToolTipIcon.Error);
                        return;
                    }
                    try
                    {
                        ActivityLog.Write(ActivityLog.Info, Tr.F("업데이트 설치: {0} → {1}", "Installing update: {0} → {1}", AppInfo.Version, u.Version.ToString(3)));
                        // 설치판이 이 앱이 꺼지길 기다리지 않도록 먼저 중복 실행 방지를 풀고, 실행한 뒤 바로 종료.
                        // /RELAUNCH=1 → 설치가 끝나면 설치판이 앱을 다시 실행 (installer\DefenderTray.iss)
                        Program.ReleaseInstance();
                        Process.Start(new ProcessStartInfo(path, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1") { UseShellExecute = false });
                        ExitThread();
                    }
                    catch (Exception ex)
                    {
                        ActivityLog.Write(ActivityLog.Failed, Tr.T("업데이트 실행 — ", "Run update — ") + ex.Message);
                        Balloon(6000, AppUpdateTitle, Tr.T("업데이트하지 못했습니다: ", "Update failed: ") + ex.Message, ToolTipIcon.Error);
                    }
                    finally { if (lockStream != null) lockStream.Dispose(); }
                });
            });
        }
    }
}
