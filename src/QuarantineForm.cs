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
    // 격리 항목 창
    class QuarantineForm : Form
    {
        static readonly Color GoneColor = SystemColors.GrayText;
        readonly ListView list;
        readonly Label summary;
        readonly Button btnRestore, btnOpen, btnHide, btnShowHidden, btnCleanup;
        static readonly Color WarnColor = Color.FromArgb(200, 110, 0), ErrorColor = Color.FromArgb(196, 43, 28);
        string notice;          // 방금 한 작업의 결과: 다음 목록 갱신 때 요약 앞에 한 번 보여 줌
        Color noticeColor;
        int cleanupBefore = -1; // '지금 정리' 전 기간 지난 항목 수 (-1 = 정리 결과 기다리는 중 아님)
        int overdueNow;
        readonly SynchronizationContext ui = new WindowsFormsSynchronizationContext();
        // 격리 파일 보관 기간과 보호 기록(탐지 기록) 보관 기간: 같은 모양의 줄 두 개
        readonly Retention quarantine = new Retention("QuarantinePurgeItemsAfterDelay", 90, Tr.T("격리 항목 보관 기간", "Quarantine retention"));
        readonly Retention history = new Retention("ScanPurgeItemsAfterDelay", 15, Tr.T("보호 기록 보관 기간", "Protection history retention"));
        List<QuarantineItem> goneItems = new List<QuarantineItem>();
        const string HiddenSetting = "QuarantineHidden";

        class Retention
        {
            public readonly string Pref, Label;
            public int Days;
            public readonly NumericUpDown Nu = new NumericUpDown { Minimum = 0, Maximum = 3650, Width = 70, Margin = new Padding(0, 5, 2, 0) };
            public readonly Button Apply = new Button { Text = Tr.T("적용", "Apply"), AutoSize = true, Enabled = false };
            public readonly ToolTip Tip = new ToolTip();
            public Retention(string pref, int days, string label)
            {
                Pref = pref; Days = days; Label = label;
                Nu.ValueChanged += (s, e) => { Apply.Enabled = (int)Nu.Value != Days; };
            }
        }
        int generation;
        bool busy;

        public QuarantineForm()
        {
            Text = Tr.T("격리 항목", "Quarantine");
            Font = new Font("Malgun Gothic", 10f);
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(900, 400);
            MinimumSize = new Size(640, 300);
            ShowInTaskbar = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true,
                HideSelection = false, MultiSelect = false, ShowItemToolTips = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            list.Columns.Add(Tr.T("위협 이름", "Threat name"), 220);
            list.Columns.Add(Tr.T("원래 위치", "Original location"), 300);
            list.Columns.Add(Tr.T("격리 시각", "Quarantined"), 140);
            list.Columns.Add(Tr.T("자동 삭제 예정", "Auto delete"), 120);
            list.Columns.Add(Tr.T("심각도", "Severity"), 70);
            list.SelectedIndexChanged += (s, e) => UpdateButtons();
            list.DoubleClick += (s, e) => RestoreSelected();
            list.Resize += (s, e) => FitPathColumn();

            // 위쪽 버튼
            btnRestore = new Button { Text = Tr.T("복원(&R)...", "Restore(&R)..."), AutoSize = true, Enabled = false };
            btnOpen = new Button { Text = Tr.T("원래 폴더 열기(&O)", "Open original folder(&O)"), AutoSize = true, Enabled = false };
            var btnHistory = new Button { Text = Tr.T("Windows 보안 보호 기록(&H)", "Windows Security protection history(&H)"), AutoSize = true, Margin = new Padding(18, 3, 3, 3) };
            btnRestore.Click += (s, e) => RestoreSelected();
            btnOpen.Click += (s, e) => OpenFolder();
            btnHistory.Click += (s, e) => OpenProtectionHistory();
            var tips = new ToolTip();
            tips.SetToolTip(btnHistory, Tr.T("항목별 영구 삭제는 Windows 보안의 보호 기록에서 할 수 있습니다", "Items can be deleted permanently one by one in Protection history in Windows Security"));
            btnHide = new Button { Text = Tr.T("목록에 없는 항목 숨기기(&D)", "Hide items not in quarantine(&D)"), AutoSize = true, Enabled = false };
            btnHide.Click += (s, e) => HideGone();
            tips.SetToolTip(btnHide, Tr.T("이 창에서만 숨깁니다. Defender의 기록과 Windows 보안의 보호 기록은 그대로입니다",
                                          "Hides them in this window only. Defender's records and Protection history in Windows Security are unchanged"));
            btnShowHidden = new Button { AutoSize = true, Visible = false };
            btnShowHidden.Click += (s, e) => ShowHidden();
            btnCleanup = new Button { Text = Tr.T("지금 정리(&C)", "Clean up now(&C)"), AutoSize = true, Visible = false };
            btnCleanup.Click += (s, e) => RunCleanup();
            tips.SetToolTip(btnCleanup, Tr.T("Windows Defender Cleanup 작업을 바로 실행합니다. 삭제는 Defender가 처리하며, 30초 뒤 목록을 다시 읽어 남은 항목 수를 보여 줍니다",
                                             "Runs the Windows Defender Cleanup task now. Defender does the deleting; the list is re-read after 30 seconds to show how many remain"));
            summary = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(16, 8, 4, 4) };
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(6, 6, 6, 2) };   // 영어 글자가 길면 줄바꿈
            top.Controls.AddRange(new Control[] { btnRestore, btnOpen, btnHistory, btnHide, btnShowHidden, btnCleanup, summary });

            // 아래: 보관 기간 두 줄 + 새로 고침/닫기
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, AutoSize = true };
            int row = 0;
            foreach (var r in new[] { quarantine, history })
            {
                var rr = r;
                rr.Apply.Click += (s, e) => ApplyRetention(rr);
                var lbl = new Label { Text = r.Label + ":", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(4, 8, 2, 4) };
                if (r == history)
                    tips.SetToolTip(lbl, Tr.T("Defender 검사 기록 폴더의 항목을 보관하는 기간입니다 (ScanPurgeItemsAfterDelay). Windows 보안의 보호 기록 화면에 언제 반영되는지는 Windows가 정합니다",
                                              "How long Defender keeps items in its scan history folder (ScanPurgeItemsAfterDelay). When this shows up in Protection history in Windows Security is up to Windows"));
                left.Controls.Add(lbl, 0, row);
                left.Controls.Add(r.Nu, 1, row);
                left.Controls.Add(new Label { Text = Tr.T("일 (0 = 자동 삭제 안 함)", "days (0 = never delete)"), AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 4, 4) }, 2, row);
                left.Controls.Add(r.Apply, 3, row);
                row++;
            }

            var btnRefresh = new Button { Text = Tr.T("새로 고침(&F)", "Refresh(&F)"), AutoSize = true };
            var btnClose = new Button { Text = Tr.T("닫기", "Close"), AutoSize = true, DialogResult = DialogResult.Cancel };
            btnRefresh.Click += (s, e) => Reload();
            btnClose.Click += (s, e) => Close();
            CancelButton = btnClose;
            var right = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Right, WrapContents = false };
            right.Controls.Add(btnClose);
            right.Controls.Add(btnRefresh);
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 84, Padding = new Padding(8, 6, 8, 6) };
            bottom.Controls.Add(left);    // Fill 먼저
            bottom.Controls.Add(right);

            Controls.Add(list);           // Fill 먼저
            Controls.Add(top);
            Controls.Add(bottom);

            Reload();
        }

        QuarantineItem Selected()
        {
            return list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as QuarantineItem : null;
        }

        void UpdateButtons()
        {
            var it = Selected();
            btnRestore.Enabled = it != null && !busy;
            btnOpen.Enabled = it != null && it.IsFile;
        }

        // 목록 읽기: WMI는 빠르고, MpCmdRun 대조는 느릴 수 있어 백그라운드에서
        public void Reload()
        {
            int gen = ++generation;
            var pref = Defender.ReadProps("MSFT_MpPreference", quarantine.Pref, history.Pref);
            foreach (var r in new[] { quarantine, history })
            {
                object pv;
                if (pref.TryGetValue(r.Pref, out pv) && pv != null) r.Days = Convert.ToInt32(pv);
                r.Nu.Value = Math.Min(r.Nu.Maximum, r.Days);
                r.Apply.Enabled = false;

                // 조직 정책으로 보관 기간이 고정돼 있으면 잠그고 이유를 툴팁으로
                PolicyValue pol = ManagedPolicy.Get(r.Pref);
                r.Nu.Enabled = pol == null;
                r.Tip.SetToolTip(r.Nu, pol == null ? null
                    : Tr.T("조직 정책(", "Locked by organization policy (") + pol.Source + Tr.T(")으로 ", ") at ") + PurgeText(Convert.ToInt32(pol.Value)) + Tr.T(" 고정되어 바꿀 수 없습니다", "; it cannot be changed"));
            }

            summary.ForeColor = SystemColors.ControlText;
            summary.Text = Tr.T("격리 목록을 읽는 중…", "Reading the quarantine list…");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<QuarantineItem> items = null;
                string error = null;
                bool listOk = false;
                try
                {
                    items = Quarantine.GetItems();
                    listOk = Quarantine.MarkInList(items);
                }
                catch (Exception ex) { error = ex.Message; }
                ui.Post(__ =>
                {
                    if (gen != generation || IsDisposed) return;
                    Fill(items, error, listOk);
                }, null);
            });
        }

        void Fill(List<QuarantineItem> items, string error, bool listOk)
        {
            list.BeginUpdate();
            list.Items.Clear();
            int active = 0, gone = 0, overdue = 0;
            goneItems = new List<QuarantineItem>();
            int hiddenCount = 0;
            if (items != null)
            {
                var hidden = new HashSet<string>(AppSettings.GetLines(HiddenSetting) ?? new string[0]);
                var keep = new List<string>();
                foreach (var it in items)
                {
                    bool isGone = it.InList == false;
                    // 숨긴 항목: 다시 격리 목록에 나타나지 않는 한 숨김 (확인 실패 = null 이어도 숨김 정보 유지).
                    // Defender 기록에서 사라졌거나 다시 격리된 항목의 키만 정리됨
                    if (StaysHidden(it.InList, hidden.Contains(HiddenKey(it)))) { keep.Add(HiddenKey(it)); continue; }
                    if (isGone) { gone++; goneItems.Add(it); } else active++;
                    // 정확히 그날 지우는 게 아니라 그날 뒤 Defender 정리 작업 때 지움. 실제로 목록에 있다고 확인된 것만 셈
                    DateTime due = it.Quarantined.AddDays(quarantine.Days);
                    if (it.InList == true && quarantine.Days > 0 && due <= DateTime.Now) overdue++;
                    string purge = quarantine.Days <= 0 ? Tr.T("자동 삭제 안 함", "Never") : Tr.F("{0} 이후", "after {0}", due.ToString("yyyy-MM-dd"));
                    var row = new ListViewItem(new[]
                    {
                        it.Name, it.Path, it.Quarantined.ToString("yyyy-MM-dd HH:mm"),
                        isGone ? Tr.T("격리 목록에 없음", "Not in quarantine") : purge, Quarantine.SeverityText(it.Severity)
                    })
                    {
                        Tag = it,
                        ToolTipText = it.Name + "\r\n" + it.Path +
                            Tr.T("\r\n탐지: ", "\r\nDetected: ") + it.Detected.ToString("yyyy-MM-dd HH:mm") +
                            (string.IsNullOrEmpty(it.Process) ? "" : Tr.T("\r\n탐지 당시 프로세스: ", "\r\nProcess at detection: ") + it.Process) +
                            (!isGone && quarantine.Days > 0 ? Tr.T("\r\n삭제 예정일이 지나면 Defender 정리 작업이 지웁니다. 정리 작업은 보통 Windows 자동 유지 관리(PC가 유휴 상태이고 전원이 연결됐을 때) 때 돌아 늦어질 수 있습니다",
                                                                   "\r\nAfter the deletion date, Defender's cleanup task deletes it. That task usually runs during Windows automatic maintenance (PC idle and plugged in), so it can be later") : "") +
                            (it.InList == null ? Tr.T("\r\n실제 격리 목록을 확인하지 못했습니다", "\r\nCould not check the actual quarantine list") : "") +
                            (isGone ? Tr.T("\r\n실제 격리 목록에는 없습니다 (이미 복원되었거나 삭제되었을 수 있음)", "\r\nNot in the actual quarantine list (it may already have been restored or deleted)") : "")
                    };
                    if (isGone) row.ForeColor = GoneColor;
                    else if (it.Severity >= 4) row.UseItemStyleForSubItems = false;
                    if (!isGone && it.Severity >= 4) row.SubItems[4].ForeColor = Color.FromArgb(196, 43, 28);
                    list.Items.Add(row);
                }
                if (error == null && keep.Count != hidden.Count) AppSettings.SetLines(HiddenSetting, keep.ToArray());
                hiddenCount = keep.Count;
            }
            btnHide.Enabled = gone > 0;
            btnShowHidden.Visible = hiddenCount > 0;
            btnShowHidden.Text = Tr.F("숨긴 항목 다시 보기 ({0})", "Show hidden items ({0})", hiddenCount);
            overdueNow = overdue;
            btnCleanup.Visible = overdue > 0 || cleanupBefore >= 0;
            if (list.Items.Count == 0)
                list.Items.Add(new ListViewItem(new[] { error != null ? Tr.T("(목록을 읽지 못했습니다)", "(could not read the list)") : Tr.T("(격리 항목 없음)", "(no quarantined items)"), error ?? "", "", "", "" }) { ForeColor = SystemColors.GrayText });
            list.EndUpdate();

            string text = error != null ? Tr.T("목록을 읽지 못했습니다", "Could not read the list") :
                Tr.T("격리 ", "Quarantined: ") + active + Tr.T("개", "") + (gone > 0 ? Tr.T(" · 목록에 없음 ", " · not in list: ") + gone + Tr.T("개", "") : "");
            Color color = error != null ? ErrorColor : SystemColors.ControlText;
            if (error == null && items != null && items.Count > 0 && !listOk)
            {
                text += Tr.T(" · 실제 격리 목록을 확인하지 못함 (목록에 없음·삭제 예정 판단 보류)", " · could not check the actual quarantine list (not-in-list and deletion status unknown)");
                color = WarnColor;
            }
            // '지금 정리' 결과: 정리 전과 비교해 실제로 지워졌는지 보여 줌
            if (cleanupBefore >= 0 && (error != null || !listOk))
            {
                notice = Tr.T("정리 결과를 확인하지 못했습니다 (격리 목록을 읽지 못함)", "Could not check the cleanup result (the quarantine list could not be read)");
                noticeColor = WarnColor;
                cleanupBefore = -1;
                btnCleanup.Enabled = true;
            }
            else if (cleanupBefore >= 0)
            {
                int removed = Math.Max(0, cleanupBefore - overdue);
                notice = overdue == 0 ? Tr.F("정리 결과: 기간 지난 항목 {0}개 모두 지워짐", "Cleanup result: all {0} item(s) past their date were deleted", cleanupBefore)
                       : Tr.F("정리 결과: {0}개 지워짐, {1}개 남음 (Defender가 아직 지우지 않음)", "Cleanup result: {0} deleted, {1} remaining (Defender has not deleted them yet)", removed, overdue);
                noticeColor = overdue == 0 ? SystemColors.ControlText : WarnColor;
                ActivityLog.Write(overdue == 0 ? ActivityLog.Internal : ActivityLog.Info, Tr.T("격리 항목 ", "Quarantine ") + notice);
                cleanupBefore = -1;
                btnCleanup.Enabled = true;
                btnCleanup.Visible = overdue > 0;
            }
            if (notice != null)
            {
                text = notice + "  ·  " + text;
                if (color == SystemColors.ControlText) color = noticeColor;
                notice = null;
            }
            summary.Text = text;
            summary.ForeColor = color;
            UpdateButtons();
        }

        void RestoreSelected()
        {
            var it = Selected();
            if (it == null || busy) return;
            RestoreMode? mode = RestoreDialog.Ask(this, it);
            if (mode == null) return;

            string folder = null;
            if (mode == RestoreMode.CopyTo)
            {
                using (var dlg = new FolderBrowserDialog { Description = Tr.T("사본을 복원할 폴더 선택 (검사 제외 폴더를 권장)", "Choose a folder for the restored copy (an excluded folder is recommended)"), ShowNewFolderButton = true })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    folder = dlg.SelectedPath;
                }
            }

            busy = true;
            UseWaitCursor = true;
            UpdateButtons();
            summary.Text = Tr.T("복원하는 중…", "Restoring…");
            RestoreMode m = mode.Value;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string error = null;
                try
                {
                    if (m == RestoreMode.AllowThreat)
                    {
                        Quarantine.AllowThreat(it.ThreatId);
                        ActivityLog.Write(ActivityLog.Internal, Tr.T("위협 허용: ", "Allowed threat: ") + it.Name);
                    }
                    else if (m == RestoreMode.ExcludeFile)
                        Defender.AddExclusionPath(it.Path);    // 모든 검사에서 제외 (기록은 자동)
                    Quarantine.Restore(it, folder);
                }
                catch (Exception ex) { error = Defender.ExplainError(ex); }

                ui.Post(__ =>
                {
                    if (IsDisposed) return;
                    busy = false;
                    UseWaitCursor = false;
                    string how = m == RestoreMode.AllowThreat ? Tr.T("위협 허용 후 복원", "restore after allowing the threat") : m == RestoreMode.ExcludeFile ? Tr.T("파일 제외 후 복원", "restore after excluding the file") : Tr.T("사본 복원", "restore a copy");
                    if (error != null)
                    {
                        ActivityLog.Write(ActivityLog.Failed, Tr.T("격리 항목 복원 (", "Restore quarantined item (") + how + ") — " + it.Path + " — " + error.Replace("\r\n", " "));
                        MessageBox.Show(this, error, Tr.T("복원 실패", "Restore failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        Reload();
                        return;
                    }
                    string dest = folder ?? it.Path;
                    ActivityLog.Write(ActivityLog.Internal, Tr.T("격리 항목 복원 (", "Restore quarantined item (") + how + "): " + it.Name + " — " + dest);
                    TrayContext.NotifyDone(new[] { Tr.T("격리 항목 복원 (", "Restore quarantined item (") + how + ")", dest });
                    Reload();
                }, null);
            });
        }

        void OpenFolder()
        {
            var it = Selected();
            if (it == null || !it.IsFile) return;
            try
            {
                string dir = Path.GetDirectoryName(it.Path);
                if (File.Exists(it.Path)) Process.Start("explorer.exe", "/select,\"" + it.Path + "\"");
                else if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                else summary.Text = Tr.T("원래 폴더가 없습니다 (드라이브가 연결되어 있지 않을 수 있음): ", "The original folder does not exist (the drive may not be connected): ") + dir;
            }
            catch { }
        }

        static void OpenProtectionHistory()
        {
            try { Process.Start("windowsdefender://history"); }
            catch { try { Process.Start("windowsdefender://threat"); } catch { } }
        }

        void RunCleanup()
        {
            try
            {
                Quarantine.RunCleanupTask();
                ActivityLog.Write(ActivityLog.Internal, Tr.F("격리 항목: Windows Defender Cleanup 작업 실행 요청 (기간 지난 항목 {0}개)", "Quarantine: requested the Windows Defender Cleanup task ({0} item(s) past their date)", overdueNow));
                cleanupBefore = overdueNow;
                btnCleanup.Enabled = false;
                summary.ForeColor = SystemColors.ControlText;
                summary.Text = Tr.T("정리 작업 실행을 요청했습니다. 30초 뒤 목록을 다시 읽어 결과를 보여 줍니다…", "Cleanup task requested. The list will be re-read in 30 seconds to show the result…");
                // 작업은 비동기로 돎: 30초 뒤 한 번 다시 읽어 정리 전과 비교 (Fill에서)
                var t = new System.Windows.Forms.Timer { Interval = 30000 };
                t.Tick += (s, e) => { t.Dispose(); if (!IsDisposed) Reload(); };
                t.Start();
            }
            catch (Exception ex)
            {
                ActivityLog.Write(ActivityLog.Failed, ex.Message);
                summary.ForeColor = ErrorColor;
                summary.Text = ex.Message;
            }
        }

        // 숨긴 항목은 다시 격리 목록에 있다고 확인될 때만 다시 보임. 확인 실패(null)로 숨김 정보를 잃지 않게
        public static bool StaysHidden(bool? inList, bool wasHidden) { return wasHidden && inList != true; }

        static string HiddenKey(QuarantineItem it) { return it.ThreatId + "|" + it.Quarantined.Ticks + "|" + it.Path; }

        // 격리 파일이 이미 없는 탐지 기록을 이 창에서 숨김 (Defender 기록 자체는 지울 공식 방법이 없음)
        void HideGone()
        {
            if (goneItems.Count == 0) return;
            // 되돌릴 수 있으므로(숨긴 항목 다시 보기) 묻지 않고 숨기고, 결과는 요약 줄에
            var lines = new List<string>(AppSettings.GetLines(HiddenSetting) ?? new string[0]);
            foreach (var it in goneItems) lines.Add(HiddenKey(it));
            AppSettings.SetLines(HiddenSetting, lines.ToArray());
            ActivityLog.Write(ActivityLog.Internal, Tr.F("격리 항목 창: 목록에 없는 항목 {0}개 숨김", "Quarantine window: hid {0} item(s) not in quarantine", goneItems.Count));
            notice = Tr.F("{0}개를 숨겼습니다", "Hid {0} item(s)", goneItems.Count);
            noticeColor = SystemColors.ControlText;
            Reload();
        }

        void ShowHidden()
        {
            AppSettings.Remove(HiddenSetting);
            ActivityLog.Write(ActivityLog.Internal, Tr.T("격리 항목 창: 숨긴 항목 다시 보기", "Quarantine window: showed hidden items again"));
            notice = Tr.T("숨긴 항목을 다시 보여 줍니다", "Hidden items are shown again");
            noticeColor = SystemColors.ControlText;
            Reload();
        }

        static string PurgeText(int days) { return days == 0 ? Tr.T("자동 삭제 안 함", "Never delete") : days + Tr.T("일", " days"); }

        void ApplyRetention(Retention r)
        {
            int days = (int)r.Nu.Value;
            try
            {
                Defender.SetPreferences(new Dictionary<string, object> { { r.Pref, (uint)days } });
                string line = r.Label + " → " + PurgeText(days);

                // 적용 뒤 다시 읽어 확인 (조직 정책이 덮어쓰면 그대로임)
                object now;
                Defender.ReadProps("MSFT_MpPreference", r.Pref).TryGetValue(r.Pref, out now);
                PolicyValue pol = ManagedPolicy.Blocks(r.Pref, days);
                if (pol != null || !ManagedPolicy.SameValue(now, days))
                {
                    string why = pol != null ? Tr.T("조직 정책(", "Organization policy (") + pol.Source + Tr.T(") 때문에 ", ") keeps it at ") + PurgeText(Convert.ToInt32(pol.Value)) + Tr.T(" 그대로입니다", "")
                                             : Tr.T("Defender가 값을 받아들이지 않았습니다", "Defender did not accept the value");
                    ActivityLog.Write(ActivityLog.Failed, line + Tr.T(" — 적용 안 됨: ", " — not applied: ") + why);
                    MessageBox.Show(this, line + Tr.T("\r\n\r\n실제로는 바뀌지 않았습니다: ", "\r\n\r\nIt was not actually changed: ") + why + ".", Tr.T("설정이 적용되지 않음", "Setting not applied"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Reload();
                    return;
                }
                ActivityLog.Write(ActivityLog.Internal, line);
                TrayContext.NotifyDone(new[] { line });
                Reload();
            }
            catch (Exception ex)
            {
                string msg = Defender.ExplainError(ex);
                ActivityLog.Write(ActivityLog.Failed, r.Label + Tr.T(" 변경 — ", " change — ") + msg.Replace("\r\n", " "));
                MessageBox.Show(this, msg, Tr.T("설정 변경 실패", "Setting change failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void FitPathColumn()
        {
            int other = 0;
            for (int i = 0; i < list.Columns.Count; i++) if (i != 1) other += list.Columns[i].Width;
            int w = list.ClientSize.Width - other - 4;
            if (w > 200) list.Columns[1].Width = w;
        }

        protected override void OnShown(EventArgs e)
        {
            list.Columns[2].Width = TextRenderer.MeasureText("2026-11-10 08:01", list.Font).Width + 20;
            list.Columns[3].Width = Math.Max(TextRenderer.MeasureText(Tr.T("격리 목록에 없음", "Not in quarantine"), list.Font).Width,
                                             TextRenderer.MeasureText(Tr.F("{0} 이후", "after {0}", "2026-11-10"), list.Font).Width) + 20;
            list.Columns[4].Width = TextRenderer.MeasureText(Tr.T("알 수 없음", "Unknown"), list.Font).Width + 20;
            FitPathColumn();
            base.OnShown(e);
        }
    }
}
