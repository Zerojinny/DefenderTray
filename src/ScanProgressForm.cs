using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

namespace DefenderTray
{
    // 수동 검사 진행 창. 닫아도 검사는 계속되고 끝나면 알림으로 알려 줌
    // 발견된 위협은 목록으로 보여 주고, 검사가 끝나면 자동 치료 결과(위협 이름·상태)를 채움
    sealed class ScanProgressForm : Form
    {
        readonly Label lblWhat, lblStats, lblCurrent, lblThreats;
        readonly ProgressBar bar;
        readonly Button btnCancel;
        readonly ListView list;
        readonly FlowLayoutPanel threatButtons;
        readonly Dictionary<string, ListViewItem> rows = new Dictionary<string, ListViewItem>(StringComparer.OrdinalIgnoreCase);
        readonly Timer timer = new Timer { Interval = 300 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        MpScan scan;
        long filesBefore;   // 앞 위치들에서 검사한 파일 수
        int threatsBefore;
        bool finished;
        public volatile bool Cancelled;

        public ScanProgressForm(string what)
        {
            Text = Tr.T("검사 중 — ", "Scanning — ") + what;
            Font = new Font("Malgun Gothic", 10f);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(0, 0, 12, 12);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Location = new Point(12, 10) };
            lblWhat = new Label { AutoSize = true, MaximumSize = new Size(520, 0), Text = what };
            lblWhat.Font = new Font(Font, FontStyle.Bold);
            bar = new ProgressBar { Width = 520, Height = 18, Maximum = 1000, Margin = new Padding(3, 8, 3, 4) };
            lblStats = new Label { AutoSize = true };
            lblCurrent = new Label { AutoSize = false, AutoEllipsis = true, Size = new Size(520, 22), ForeColor = SystemColors.GrayText };
            lblThreats = new Label { AutoSize = true, Margin = new Padding(3, 2, 3, 8) };
            list = new ListView { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, ShowItemToolTips = true, Size = new Size(520, 130), Visible = false };
            list.Columns.Add(Tr.T("파일 (마우스를 올리면 전체 경로)", "File (hover for full path)"), 250);
            list.Columns.Add(Tr.T("위협", "Threat"), 170);
            list.Columns.Add(Tr.T("상태", "Status"), 80);
            threatButtons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 8), Visible = false };
            var btnOpen = new Button { AutoSize = true, Text = Tr.T("파일 위치 열기(&O)", "Open file location(&O)"), Enabled = false };
            btnOpen.Click += (s, e) => { if (list.SelectedItems.Count > 0) OpenLocation((string)list.SelectedItems[0].Tag); };
            list.SelectedIndexChanged += (s, e) => btnOpen.Enabled = list.SelectedItems.Count > 0;
            list.DoubleClick += (s, e) => { if (list.SelectedItems.Count > 0) OpenLocation((string)list.SelectedItems[0].Tag); };
            var btnQuarantine = new Button { AutoSize = true, Text = Tr.T("격리 항목 열기(복원)(&Q)...", "Open quarantine (restore)(&Q)...") };
            btnQuarantine.Click += (s, e) => TrayContext.ShowQuarantine();
            threatButtons.Controls.Add(btnOpen);
            threatButtons.Controls.Add(btnQuarantine);
            root.Controls.AddRange(new Control[] { lblWhat, bar, lblStats, lblCurrent, lblThreats, list, threatButtons });
            root.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 8),
                Text = Tr.T("진행률은 Defender가 추정한 값입니다. 창을 닫아도 검사는 계속되고, 끝나면 알려 드립니다.", "Progress is Defender's own estimate. Closing this window does not stop the scan; you'll be notified when it finishes.")
            });
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = 526, Margin = new Padding(0) };
            var btnClose = new Button { AutoSize = true, Text = Tr.T("닫기", "Close") };
            btnClose.Click += (s, e) => Close();
            btnCancel = new Button { AutoSize = true, Text = Tr.T("검사 취소", "Cancel scan") };
            btnCancel.Click += (s, e) =>
            {
                Cancelled = true;
                btnCancel.Enabled = false;
                lblCurrent.Text = Tr.T("취소하는 중…", "Cancelling…");
                if (scan != null) scan.Abort();
            };
            buttons.Controls.Add(btnClose);
            buttons.Controls.Add(btnCancel);
            root.Controls.Add(buttons);
            Controls.Add(root);
            CancelButton = btnClose;

            timer.Tick += (s, e) => UpdateView();
            timer.Start();
            FormClosed += (s, e) => timer.Dispose();
        }

        // 다음 위치 검사 시작. scan = null 이면 진행 정보를 받을 수 없음(WMI 검사): 막대만 움직임
        public void Begin(MpScan s, string target, int index, int count)
        {
            if (IsDisposed) return;
            if (scan != null) { filesBefore += System.Threading.Interlocked.Read(ref scan.Files); threatsBefore += scan.Threats; }
            scan = s;
            lblWhat.Text = count > 1 ? Tr.F("{0} ({1}/{2}번째 위치)", "{0} (location {1} of {2})", target, index, count) : target;
            bar.Style = s == null ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
            btnCancel.Enabled = s != null && !Cancelled;
            UpdateView();
        }

        // 검사가 끝난 뒤 감지 기록에서 찾은 위협 이름·상태 (items[i]는 paths[i]의 기록, 없으면 null)
        public void ShowResults(IList<string> paths, QuarantineItem[] items)
        {
            if (IsDisposed) return;
            for (int i = 0; i < paths.Count; i++)
            {
                ListViewItem row = AddRow(paths[i]);
                QuarantineItem it = items[i];
                row.SubItems[1].Text = it == null ? "" : it.Name;
                row.SubItems[2].Text = it == null ? Tr.T("확인 못 함", "Unknown") : Quarantine.StatusText(it.Status);
                row.ForeColor = it != null && Quarantine.IsRemediated(it.Status) ? SystemColors.ControlText : Color.FromArgb(196, 43, 28);
            }
            threatButtons.Visible = paths.Count > 0;
            ShowThreatCount();
        }

        ListViewItem AddRow(string path)
        {
            ListViewItem row;
            if (rows.TryGetValue(path, out row)) return row;
            // 경로가 길어 이름이 잘리지 않도록 파일 이름(압축 안이면 "a.zip->b.exe")을 앞에
            int arrow = path.IndexOf("->", StringComparison.Ordinal);
            int cut = path.LastIndexOf('\\', arrow > 0 ? arrow : path.Length - 1);
            string shown = cut > 0 ? path.Substring(cut + 1) + "  —  " + path.Substring(0, cut) : path;
            row = new ListViewItem(new[] { shown, "", Tr.T("발견", "Found") }) { ToolTipText = path, Tag = path };
            rows[path] = row;
            list.Items.Add(row);
            list.Visible = true;
            return row;
        }

        // 압축 파일 안("a.zip->b.exe")이면 압축 파일. 격리되어 없으면 폴더만 엶
        static void OpenLocation(string path)
        {
            int arrow = path.IndexOf("->", StringComparison.Ordinal);
            if (arrow > 0) path = path.Substring(0, arrow);
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else
                {
                    string dir = Path.GetDirectoryName(path);
                    if (dir != null && Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            }
            catch { }
        }

        public void Finish(string summary)
        {
            if (IsDisposed) return;
            UpdateView();
            finished = true;
            timer.Stop();
            Text = Tr.T("검사 끝남", "Scan finished");
            bar.Style = ProgressBarStyle.Continuous;
            if (!Cancelled) bar.Value = bar.Maximum;
            btnCancel.Enabled = false;
            lblCurrent.Text = summary;
            lblCurrent.ForeColor = SystemColors.ControlText;
        }

        public long FilesTotal { get { return filesBefore + (scan == null ? 0 : System.Threading.Interlocked.Read(ref scan.Files)); } }
        public int ThreatsTotal { get { return threatsBefore + (scan == null ? 0 : scan.Threats); } }

        void UpdateView()
        {
            if (finished) return;
            TimeSpan t = clock.Elapsed;
            string elapsed = Tr.T("경과 ", "elapsed ") + string.Format("{0:00}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
            if (scan == null)
            {
                lblStats.Text = elapsed;
                return;
            }
            int ppm = Math.Max(0, Math.Min(1000000, scan.Ppm));
            bar.Value = ppm / 1000;
            lblStats.Text = Tr.F("검사한 파일 {0:N0}개 · 약 {1:0.0}% · ", "{0:N0} files scanned · about {1:0.0}% · ", FilesTotal, ppm / 10000.0) + elapsed;
            string cur = scan.Current;
            if (cur != null && !Cancelled) lblCurrent.Text = cur;
            foreach (string f in scan.Found) AddRow(f);
            ShowThreatCount();
        }

        // Defender의 위협 수는 종류 단위(같은 위협이 파일 2개면 1) → 발견 파일 수와 큰 쪽
        void ShowThreatCount()
        {
            int threats = Math.Max(ThreatsTotal, rows.Count);
            lblThreats.Text = Tr.F("발견된 위협 {0}개", "{0} threat(s) found", threats);
            lblThreats.ForeColor = threats > 0 ? Color.FromArgb(196, 43, 28) : SystemColors.ControlText;
        }
    }
}
