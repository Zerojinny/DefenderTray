using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace DefenderTray
{
    // 공격 표면 감소(ASR) 규칙: 설정 창 열기, 처음 실행 기본값, 차단·감사 알림
    partial class TrayContext
    {
        bool asrNotify = AppSettings.Get("AsrNotify") != "0";
        ToolStripMenuItem asrNotifyItem;
        // 같은 규칙·파일 알림은 10분에 한 번 (감사 모드에서는 같은 프로그램이 계속 기록됨)
        readonly Dictionary<string, DateTime> asrSeen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        static string AsrHitTitle { get { return Tr.T("🛡 ASR 규칙이 실행을 막음", "🛡 ASR rule blocked a program"); } }
        static string AsrAuditTitle { get { return Tr.T("ASR 감사 기록 (막지는 않음)", "ASR audit (not blocked)"); } }
        static string AsrDefaultsTitle { get { return Tr.T("ASR 권장 규칙을 감사 모드로 켬", "Recommended ASR rules turned on in audit mode"); } }

        ToolStripMenuItem BuildAsrNotifyItem()
        {
            asrNotifyItem = new ToolStripMenuItem(Tr.T("ASR 규칙 차단·감사 알림(&R)", "ASR rule block/audit notifications(&R)"), null, (s, e) =>
            {
                asrNotify = !asrNotify;
                asrNotifyItem.Checked = asrNotify;
                AppSettings.Set("AsrNotify", asrNotify ? "1" : "0");
                ActivityLog.Write(ActivityLog.Info, Tr.T("설정: ASR 규칙 알림 ", "Setting: ASR rule notifications ") + (asrNotify ? Tr.T("켬", "on") : Tr.T("끔", "off")));
            })
            {
                Checked = asrNotify,
                ToolTipText = Tr.T("공격 표면 감소(ASR) 규칙이 프로그램을 막거나 감사로 기록하면 알립니다. 끄더라도 기록 보기에는 남습니다.", "Notifies you when an attack surface reduction (ASR) rule blocks or audits a program. Still recorded in the log when off.")
            };
            return asrNotifyItem;
        }

        void HandleAsrHits(List<DefenderChange> hits, bool startup)
        {
            var lines = new List<string>();
            bool anyBlock = false;
            DateTime now = DateTime.Now;
            foreach (DefenderChange c in hits)
            {
                string key = c.Kind + "|" + c.Value + "|" + c.AsrBlocked;
                DateTime last;
                if (asrSeen.TryGetValue(key, out last) && now - last < TimeSpan.FromMinutes(10)) continue;
                asrSeen[key] = now;
                string text = c.Text + (string.IsNullOrEmpty(c.Process) ? "" : Tr.T(" (실행: ", " (by ") + c.Process + ")");
                ActivityLog.Write(ActivityLog.Info, text, c.Time);
                lines.Add(c.Text);
                if (c.AsrBlocked) anyBlock = true;
            }
            if (asrSeen.Count > 500) asrSeen.Clear();
            if (lines.Count == 0 || !asrNotify) return;
            if (logForm != null && !logForm.IsDisposed) logForm.Reload();
            Balloon(8000, anyBlock ? AsrHitTitle : AsrAuditTitle, Summarize(lines, Tr.T("클릭하면 ASR 규칙 설정 열기", "Click to open ASR rule settings")),
                anyBlock ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }

        // 처음 실행할 때 한 번: 권장 규칙 중 설정 안 된 것만 감사로
        void ApplyAsrDefaults()
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<string> done;
                try { done = Asr.ApplyDefaultsOnce(); } catch { return; }
                if (done.Count == 0) return;
                OnUi(() => Balloon(8000, AsrDefaultsTitle, Summarize(done, Tr.T("감사는 기록만 합니다. 클릭하면 ASR 규칙 설정 열기", "Audit only records. Click to open ASR rule settings")), ToolTipIcon.Info));
            });
        }

        bool IsAsrBalloon(string title) { return title == AsrHitTitle || title == AsrAuditTitle || title == AsrDefaultsTitle; }

        // 권장 설정의 나머지 두 항목 (ASR 창에서 함께 켬)
        public static void GetPresetOptions(out bool removeAdded, out bool driveScan)
        {
            removeAdded = instance != null && instance.revertAdd;
            driveScan = instance != null && instance.suggestDriveScan;
        }

        public static void SetPresetOptions(bool removeAdded, bool driveScan)
        {
            if (instance == null) return;
            if (instance.revertAdd != removeAdded) instance.ToggleRevert("RevertAdd");
            if (instance.suggestDriveScan != driveScan) instance.ToggleDriveSuggest();
        }

        static AsrForm asrForm;

        static void ShowAsrSettings()
        {
            if (asrForm == null || asrForm.IsDisposed)
            {
                asrForm = new AsrForm();
                asrForm.Show();
            }
            else if (asrForm.WindowState == FormWindowState.Minimized) asrForm.WindowState = FormWindowState.Normal;
            asrForm.TopMost = true;
            asrForm.Activate();
            asrForm.TopMost = false;
        }
    }
}
