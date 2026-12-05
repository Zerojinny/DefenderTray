using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DefenderTray
{
    partial class TrayContext
    {
        // ===== 연결된 드라이브 수동 검사 =====
        ToolStripMenuItem BuildScanMenu()
        {
            var m = new ToolStripMenuItem(Tr.T("연결된 드라이브 수동 검사(&C)", "Scan a connected drive(&C)"));
            m.DropDownOpening += (s, e) => RebuildScanMenu(m);
            RebuildScanMenu(m);
            return m;
        }

        void RebuildScanMenu(ToolStripMenuItem m)
        {
            m.DropDownItems.Clear();
            int count = 0;
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady) continue;
                    if (d.DriveType != DriveType.Removable && d.DriveType != DriveType.Fixed) continue;
                    string label = "";
                    try { label = string.IsNullOrEmpty(d.VolumeLabel) ? "" : " (" + d.VolumeLabel + ")"; } catch { }
                    string typeTxt = d.DriveType == DriveType.Removable ? Tr.T("이동식", "Removable") : Tr.T("고정", "Fixed");
                    string root = d.RootDirectory.FullName;
                    var item = new ToolStripMenuItem(root + label + " — " + typeTxt + Tr.T(" 검사", " — scan"));
                    item.Click += (s, e) => StartScan(root);
                    m.DropDownItems.Add(item);
                    count++;
                }
                catch { }
            }
            if (count == 0)
                m.DropDownItems.Add(new ToolStripMenuItem(Tr.T("(검사할 드라이브 없음)", "(no drives to scan)")) { Enabled = false });
        }

        void StartScan(string root) { StartScans(new[] { root }); }

        // 제외 목록 창 등에서 검사 요청. 트레이가 없으면 false
        public static bool RequestScan(IList<string> targets)
        {
            if (instance == null || targets == null || targets.Count == 0) return false;
            instance.StartScans(targets);
            return true;
        }

        // 빠른 검사(1) / 전체 검사(2) 시작. 트레이가 없으면 false
        public static bool RequestTypedScan(int scanType)
        {
            if (instance == null) return false;
            string what = scanType == 2 ? Tr.T("전체 검사", "Full scan") : Tr.T("빠른 검사", "Quick scan");
            instance.RunScans(what, new[] { new KeyValuePair<int, string>(scanType, null) });
            return true;
        }

        static ScheduleForm scheduleForm;
        static QuarantineForm quarantineForm;

        internal static void ShowQuarantine()
        {
            if (quarantineForm == null || quarantineForm.IsDisposed)
            {
                quarantineForm = new QuarantineForm();
                quarantineForm.Show();
            }
            else
            {
                quarantineForm.Reload();
                if (quarantineForm.WindowState == FormWindowState.Minimized) quarantineForm.WindowState = FormWindowState.Normal;
            }
            quarantineForm.TopMost = true;
            quarantineForm.Activate();
            quarantineForm.TopMost = false;
        }

        static void ShowSchedule()
        {
            if (scheduleForm == null || scheduleForm.IsDisposed)
            {
                scheduleForm = new ScheduleForm();
                scheduleForm.Show();
            }
            else if (scheduleForm.WindowState == FormWindowState.Minimized) scheduleForm.WindowState = FormWindowState.Normal;
            scheduleForm.TopMost = true;
            scheduleForm.Activate();
            scheduleForm.TopMost = false;
        }

        // 발견 경로의 감지 기록. 치료 직후에는 상태가 늦게 바뀔 수 있어 몇 번 다시 읽음
        static QuarantineItem[] LookupThreats(IList<string> paths)
        {
            var items = new QuarantineItem[paths.Count];
            for (int tries = 0; paths.Count > 0 && tries < 5; tries++)
            {
                if (tries > 0) Thread.Sleep(2000);
                try { items = Quarantine.Find(paths); } catch { }
                if (Array.TrueForAll(items, it => it != null && it.Status != 1)) break;
            }
            return items;
        }

        // 여러 위치를 차례로 검사 (동시에 여러 검사를 걸면 Defender가 거부할 수 있음)
        void StartScans(IList<string> targets)
        {
            var jobs = new List<KeyValuePair<int, string>>();
            foreach (string t in targets) jobs.Add(new KeyValuePair<int, string>(3, t));
            RunScans(jobs.Count == 1 ? jobs[0].Value : jobs.Count + Tr.T("개 위치", " locations"), jobs);
        }

        // 검사(종류, 경로)를 차례로 실행하며 진행 창에 보여 줌. 창을 닫아도 검사는 계속되고 끝나면 알림
        void RunScans(string what, IList<KeyValuePair<int, string>> jobs)
        {
            var form = new ScanProgressForm(what);
            form.Show();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var failed = new List<string>();
                var foundPaths = new List<string>();
                long files = 0; int threats = 0;
                bool detail = MpScan.Available, cancelled = false;
                for (int i = 0; i < jobs.Count && !cancelled && !form.Cancelled; i++)
                {
                    int type = jobs[i].Key, n = i + 1;
                    string name = jobs[i].Value ?? what;
                    MpScan scan = detail ? new MpScan() : null;
                    OnUi(() => form.Begin(scan, name, n, jobs.Count));
                    ActivityLog.Write(ActivityLog.Info, name + Tr.T(" 검사 시작", ": scan started"));
                    try
                    {
                        if (scan != null) cancelled = !scan.Run(type, jobs[i].Value);
                        else if (type == 3) Defender.StartCustomScan(jobs[i].Value);
                        else Defender.StartScanOfType(type);
                        string tail = scan == null ? "" : Tr.F(" (파일 {0:N0}개, 위협 {1}개)", " ({0:N0} files, {1} threat(s))", Interlocked.Read(ref scan.Files), scan.Threats);
                        ActivityLog.Write(cancelled ? ActivityLog.Failed : ActivityLog.Info, name + (cancelled ? Tr.T(" 검사 취소됨", ": scan cancelled") : Tr.T(" 검사 완료", ": scan finished")) + tail);
                    }
                    catch (Exception ex)
                    {
                        ActivityLog.Write(ActivityLog.Failed, name + Tr.T(" 검사 — ", ": scan — ") + ex.Message);
                        failed.Add(name + " — " + ex.Message);
                    }
                    if (scan != null)
                    {
                        files += Interlocked.Read(ref scan.Files); threats += scan.Threats;
                        foreach (string f in scan.Found) if (!foundPaths.Contains(f)) foundPaths.Add(f);
                    }
                }
                cancelled |= form.Cancelled;
                QuarantineItem[] items = LookupThreats(foundPaths);
                int notFixed = 0;
                for (int i = 0; i < foundPaths.Count; i++)
                {
                    QuarantineItem it = items[i];
                    bool ok = it != null && Quarantine.IsRemediated(it.Status);
                    if (!ok) notFixed++;
                    ActivityLog.Write(ok ? ActivityLog.Info : ActivityLog.Failed, Tr.T("검사에서 발견: ", "Found by scan: ") + foundPaths[i] +
                        (it == null ? "" : " — " + it.Name + " — " + Quarantine.StatusText(it.Status)));
                }
                OnUi(() =>
                {
                    form.ShowResults(foundPaths, items);
                    string found = notFixed > 0
                        ? Tr.F("위협 {0}개 발견, 그중 {1}개는 치료되지 않았습니다. 목록을 확인하세요.", "{0} threat(s) found; {1} not remediated. Check the list.", Math.Max(threats, foundPaths.Count), notFixed)
                        : threats > 0 || foundPaths.Count > 0
                        ? Tr.F("위협 {0}개를 발견해 치료했습니다.", "Found and remediated {0} threat(s).", Math.Max(threats, foundPaths.Count))
                        : detail ? Tr.T("발견된 위협이 없습니다.", "No threats found.")
                        : Tr.T("발견된 위협은 Windows 보안 → 보호 기록에서 확인하세요.", "Check Windows Security → Protection history for any threats found.");
                    string count = detail ? Tr.F("파일 {0:N0}개 검사. ", "{0:N0} files scanned. ", files) : "";
                    if (failed.Count > 0)
                    {
                        form.Finish(Summarize(failed, null));
                        Balloon(6000, Tr.T("검사 실패", "Scan failed"), Summarize(failed, null), ToolTipIcon.Error);
                    }
                    else if (cancelled)
                    {
                        form.Finish(Tr.T("검사를 취소했습니다. ", "Scan cancelled. ") + count + (threats > 0 ? found : ""));
                        Balloon(5000, Tr.T("검사 취소됨", "Scan cancelled"), what + Tr.T(" 검사를 취소했습니다.", ": scan cancelled."), ToolTipIcon.Info);
                    }
                    else
                    {
                        form.Finish(count + found);
                        Balloon(5000, Tr.T("검사 완료", "Scan finished"), what + Tr.T(" 검사가 끝났습니다.\r\n", ": scan finished.\r\n") + count + found,
                            threats > 0 || foundPaths.Count > 0 ? ToolTipIcon.Warning : ToolTipIcon.Info);
                    }
                    if (scheduleForm != null && !scheduleForm.IsDisposed) scheduleForm.RefreshScanTimes();
                });
            });
        }
    }
}
