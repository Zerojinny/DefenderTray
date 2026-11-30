using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DefenderTray
{
    // 공격 표면 감소(ASR) 규칙 창: 규칙마다 관리 안 함 / 끔 / 감사 / 경고 / 차단, 권장 설정(USB 바이러스 대비)
    class AsrForm : Form
    {
        // 콤보 상자 순서 (null = 관리 안 함)
        static readonly int?[] Choices = { null, Asr.Off, Asr.Audit, Asr.Warn, Asr.Block };

        class Row
        {
            public string Id;
            public ComboBox Mode;
            public Label Note;
            public string LockedBy;
        }

        readonly List<Row> rows = new List<Row>();
        readonly Button btnApply;
        readonly Label lblResult, lblPresetState, lblRtp;
        readonly CheckBox chkRemoveAdded, chkDriveScan;
        bool loading;

        public AsrForm()
        {
            Text = Tr.T("공격 표면 감소(ASR) 규칙", "Attack surface reduction (ASR) rules");
            Font = new Font("Malgun Gothic", 10f);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(0, 0, 12, 12);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Location = new Point(12, 10) };
            root.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(660, 0), Margin = new Padding(0, 0, 0, 6), ForeColor = SystemColors.GrayText,
                Text = Tr.T("악성코드가 자주 쓰는 동작을 막는 규칙입니다. 처음에는 감사로 켜서 기록 보기에 정상 프로그램이 걸리지 않는지 확인한 뒤 차단으로 바꾸세요. ", "These rules stop behaviors that malware often uses. Start with Audit, check the log for legitimate programs, then switch to Block. ") +
                       Tr.T("'관리 안 함'은 규칙을 지워 Windows 기본값(꺼짐)으로 둡니다. 실시간 보호가 켜져 있어야 동작합니다.", "'Not configured' removes the rule (Windows default: off). Real-time protection must be on.")
            });
            lblRtp = new Label { AutoSize = true, MaximumSize = new Size(660, 0), Margin = new Padding(0, 0, 0, 6), ForeColor = Color.FromArgb(196, 43, 28), Visible = false };
            root.Controls.Add(lblRtp);

            EventHandler changed = (s, e) => { if (!loading) { btnApply.Enabled = true; lblResult.Text = ""; UpdatePresetState(); } };

            // --- 권장 설정 ---
            var gp = new GroupBox
            {
                Text = Tr.T("권장 설정 (USB 바이러스 대비)", "Recommended (USB malware)"), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8), Margin = new Padding(0, 0, 0, 10), MinimumSize = new Size(660, 0)
            };
            var pf = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            pf.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(630, 0),
                Text = Tr.T("외부에서 추가한 제외 삭제와 새 드라이브 검사 제안을 켜고, ASR 규칙 \"USB에서 실행되는 신뢰할 수 없는·서명 없는 프로세스 차단\"과 \"복사되거나 위장한 시스템 도구 사용 차단\"을 넣습니다.",
                            "Turns on removing exclusions added elsewhere and the new-drive scan suggestion, and adds the ASR rules \"Block untrusted and unsigned processes that run from USB\" and \"Block use of copied or impersonated system tools\".")
            });
            chkRemoveAdded = new CheckBox { AutoSize = true, Text = Tr.T("외부에서 추가한 제외 삭제", "Remove exclusions added elsewhere"), Margin = new Padding(3, 6, 3, 0) };
            chkDriveScan = new CheckBox { AutoSize = true, Text = Tr.T("새 드라이브 연결 시 검사 제안", "Suggest a scan for new drives"), Margin = new Padding(3, 0, 3, 3) };
            chkRemoveAdded.CheckedChanged += changed;
            chkDriveScan.CheckedChanged += changed;
            pf.Controls.Add(chkRemoveAdded);
            pf.Controls.Add(chkDriveScan);
            lblPresetState = new Label { AutoSize = true, MaximumSize = new Size(630, 0), Margin = new Padding(3, 4, 3, 4) };
            pf.Controls.Add(lblPresetState);
            var pb = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var btnAudit = new Button { Text = Tr.T("감사로 넣기", "Add as Audit"), AutoSize = true };
            var btnBlock = new Button { Text = Tr.T("차단으로 넣기", "Add as Block"), AutoSize = true };
            btnAudit.Click += (s, e) => UsePreset(Asr.Audit);
            btnBlock.Click += (s, e) => UsePreset(Asr.Block);
            pb.Controls.Add(btnAudit);
            pb.Controls.Add(btnBlock);
            pf.Controls.Add(pb);
            gp.Controls.Add(pf);
            root.Controls.Add(gp);

            // --- 규칙 표 (길어서 스크롤) ---
            var table = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foreach (string[] r in Asr.Rules)
            {
                var row = new Row { Id = r[0] };
                var name = new Label { AutoSize = true, MaximumSize = new Size(400, 0), Text = Tr.T(r[1], r[2]), Margin = new Padding(3, 7, 8, 3) };
                if (Array.IndexOf(Asr.Preset, r[0]) >= 0) name.Font = new Font(Font, FontStyle.Bold);
                row.Mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Margin = new Padding(3, 3, 8, 3), AccessibleName = Tr.T(r[1], r[2]) };
                foreach (int? c in Choices) row.Mode.Items.Add(Asr.ModeName(c));
                row.Mode.SelectedIndexChanged += changed;
                row.Note = new Label { AutoSize = true, MaximumSize = new Size(180, 0), Margin = new Padding(0, 7, 3, 3), ForeColor = SystemColors.GrayText };
                table.Controls.Add(name);
                table.Controls.Add(row.Mode);
                table.Controls.Add(row.Note);
                rows.Add(row);
            }
            var scroll = new Panel { AutoScroll = true, Size = new Size(700, 360), Margin = new Padding(0, 0, 0, 8), BorderStyle = BorderStyle.FixedSingle };
            scroll.Controls.Add(table);
            root.Controls.Add(scroll);

            var btnAllAudit = new Button { Text = Tr.T("모두 감사로", "All to Audit"), AutoSize = true };
            btnAllAudit.Click += (s, e) => { foreach (Row r in rows) if (r.Mode.Enabled) r.Mode.SelectedIndex = Array.IndexOf(Choices, (int?)Asr.Audit); };
            lblResult = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 0) };
            btnApply = new Button { Text = Tr.T("적용(&A)", "Apply(&A)"), AutoSize = true, Enabled = false };
            var btnClose = new Button { Text = Tr.T("닫기", "Close"), AutoSize = true, DialogResult = DialogResult.Cancel };
            btnApply.Click += (s, e) => Apply();
            btnClose.Click += (s, e) => Close();
            CancelButton = btnClose;
            var bottom = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false, MinimumSize = new Size(700, 0) };
            bottom.Controls.Add(btnClose);
            bottom.Controls.Add(btnApply);
            bottom.Controls.Add(lblResult);
            var bl = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            bl.Controls.Add(btnAllAudit);
            root.Controls.Add(bl);
            root.Controls.Add(bottom);
            Controls.Add(root);

            LoadValues();
        }

        void LoadValues()
        {
            loading = true;
            Dictionary<string, int> cur = Asr.Get();
            foreach (Row r in rows)
            {
                int v;
                int? now = cur.TryGetValue(r.Id, out v) ? v : (int?)null;
                int idx = Array.IndexOf(Choices, now);
                r.Mode.SelectedIndex = idx >= 0 ? idx : 0;
                r.LockedBy = Asr.LockedBy(r.Id);
                r.Mode.Enabled = r.LockedBy == null;
                r.Note.Text = r.LockedBy != null ? Tr.F("{0}으로 고정", "Fixed by {0}", r.LockedBy) : "";
                if (idx < 0 && now.HasValue) r.Note.Text = Tr.T("지금: ", "Now: ") + now.Value;
            }
            bool removeAdded, driveScan;
            TrayContext.GetPresetOptions(out removeAdded, out driveScan);
            chkRemoveAdded.Checked = removeAdded;
            chkDriveScan.Checked = driveScan;
            bool rtpOff = Defender.GetState() == RtpState.Off;
            lblRtp.Text = Tr.T("⚠ 실시간 보호가 꺼져 있어 지금은 ASR 규칙이 동작하지 않습니다.", "⚠ Real-time protection is off, so ASR rules are not running now.");
            lblRtp.Visible = rtpOff;
            btnApply.Enabled = false;
            loading = false;
            UpdatePresetState();
        }

        int? Selected(Row r) { return r.Mode.SelectedIndex < 0 ? null : Choices[r.Mode.SelectedIndex]; }

        void UsePreset(int action)
        {
            foreach (Row r in rows)
                if (Array.IndexOf(Asr.Preset, r.Id) >= 0 && r.Mode.Enabled) r.Mode.SelectedIndex = Array.IndexOf(Choices, (int?)action);
            chkRemoveAdded.Checked = true;
            chkDriveScan.Checked = true;
            btnApply.Enabled = true;
            lblResult.Text = Tr.T("적용을 눌러야 반영됩니다.", "Click Apply to save.");
            UpdatePresetState();
        }

        // 권장 4개 중 몇 개가 켜졌는지 (화면 값 기준, 적용 전 포함)
        void UpdatePresetState()
        {
            int on = (chkRemoveAdded.Checked ? 1 : 0) + (chkDriveScan.Checked ? 1 : 0), audit = 0;
            foreach (Row r in rows)
            {
                if (Array.IndexOf(Asr.Preset, r.Id) < 0) continue;
                int? v = Selected(r);
                if (v == Asr.Block || v == Asr.Audit || v == Asr.Warn) on++;
                if (v == Asr.Audit || v == Asr.Warn) audit++;
            }
            int total = 2 + Asr.Preset.Length;
            lblPresetState.Text = Tr.F("권장 {0}개 중 {1}개 켜짐", "{1} of {0} recommended settings on", total, on) +
                                  (audit > 0 ? Tr.F(" (그중 {0}개는 감사 — 기록만 함)", " ({0} in Audit — logging only)", audit) : "");
            lblPresetState.ForeColor = on == total && audit == 0 ? Color.FromArgb(46, 160, 67) : SystemColors.ControlText;
        }

        void Apply()
        {
            var done = new List<string>();
            var failed = new List<string>();
            Dictionary<string, int> cur = Asr.Get();
            var wanted = new Dictionary<string, int?>();
            foreach (Row r in rows)
            {
                if (r.LockedBy != null) continue;
                int v;
                int? before = cur.TryGetValue(r.Id, out v) ? v : (int?)null;
                int? want = Selected(r);
                if (before == want) continue;
                wanted[r.Id] = want;
                try { Asr.Set(r.Id, want, before); done.Add(Asr.Describe(r.Id, before, want)); }
                catch (Exception ex) { failed.Add(Asr.Describe(r.Id, before, want) + " — " + ex.Message.Replace("\r\n", " ")); }
            }
            // 일부 규칙은 Windows 버전·동작(경고 등)에 따라 받아들이지 않으므로 다시 읽어 확인
            if (wanted.Count > 0)
            {
                Dictionary<string, int> after = Asr.Get();
                foreach (var kv in wanted)
                {
                    int v;
                    int? now = after.TryGetValue(kv.Key, out v) ? v : (int?)null;
                    if (now == kv.Value) continue;
                    string line = Asr.Describe(kv.Key, now, kv.Value);
                    done.RemoveAll(d => d.StartsWith(Tr.F("ASR 규칙 \"{0}\": ", "ASR rule \"{0}\": ", Asr.Name(kv.Key)), StringComparison.Ordinal));
                    if (!failed.Exists(f => f.StartsWith(line, StringComparison.Ordinal))) failed.Add(line + Tr.T(" — 적용되지 않음", " — not applied"));
                }
            }
            TrayContext.SetPresetOptions(chkRemoveAdded.Checked, chkDriveScan.Checked);
            TrayContext.NotifyDone(done);
            LoadValues();

            if (failed.Count == 0) { lblResult.ForeColor = SystemColors.ControlText; lblResult.Text = Tr.T("적용했습니다.", "Applied."); }
            else
            {
                lblResult.ForeColor = Color.FromArgb(196, 43, 28);
                lblResult.Text = done.Count > 0 ? Tr.T("일부만 적용했습니다.", "Partly applied.") : Tr.T("적용되지 않았습니다.", "Not applied.");
                MessageBox.Show(this, string.Join("\r\n", failed.ToArray()), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
