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
    // 격리 항목 조회·복원
    //   목록: WMI MSFT_MpThreatDetection 중 ThreatStatusID = 3(격리됨), 이름은 MSFT_MpThreat
    //   확인: MpCmdRun -Restore -ListAll (실제 격리 목록, 관리자 권한)
    //   복원: MpCmdRun -Restore -FilePath <원래 경로> [-Path <폴더>]
    //   항목별 영구 삭제는 공식 방법이 없음 → Windows 보안 보호 기록에서
    class QuarantineItem
    {
        public long ThreatId;
        public string Name;
        public int Severity;
        public string Path;        // 파일이면 원래 경로, 아니면 리소스 원문
        public bool IsFile;
        public DateTime Detected;
        public DateTime Quarantined;
        public string Process;
        public bool? InList;       // MpCmdRun 격리 목록에 있는지 (null = 확인 못 함)
        public int Status;         // ThreatStatusID (3 = 격리됨)
    }

    static class Quarantine
    {
        const string Ns = @"root\Microsoft\Windows\Defender";

        public static List<QuarantineItem> GetItems() { return Query("ThreatStatusID = 3"); }

        // 검사에서 발견한 경로(압축 안이면 "a.zip->b.exe")의 감지 기록. 경로마다 하나, 못 찾으면 null
        public static QuarantineItem[] Find(IList<string> paths)
        {
            var r = new QuarantineItem[paths.Count];
            foreach (QuarantineItem it in Query(null))
                for (int i = 0; i < paths.Count; i++)
                    if (string.Equals(it.Path, paths[i], StringComparison.OrdinalIgnoreCase) && (r[i] == null || it.Detected > r[i].Detected)) r[i] = it;
            return r;
        }

        static List<QuarantineItem> Query(string where)
        {
            var names = new Dictionary<long, KeyValuePair<string, int>>();
            try
            {
                using (var s = new ManagementObjectSearcher(Ns, "SELECT ThreatID, ThreatName, SeverityID FROM MSFT_MpThreat"))
                    foreach (ManagementObject mo in s.Get())
                        names[Convert.ToInt64(mo["ThreatID"])] = new KeyValuePair<string, int>(
                            (mo["ThreatName"] ?? "").ToString(), mo["SeverityID"] == null ? 0 : Convert.ToInt32(mo["SeverityID"]));
            }
            catch { }

            var list = new List<QuarantineItem>();
            using (var s = new ManagementObjectSearcher(Ns,
                "SELECT ThreatID, Resources, InitialDetectionTime, RemediationTime, ProcessName, ThreatStatusID FROM MSFT_MpThreatDetection" + (where == null ? "" : " WHERE " + where)))
            {
                foreach (ManagementObject mo in s.Get())
                {
                    long id = Convert.ToInt64(mo["ThreatID"]);
                    KeyValuePair<string, int> nm;
                    names.TryGetValue(id, out nm);
                    DateTime det = Dmtf(mo["InitialDetectionTime"]) ?? DateTime.MinValue;
                    DateTime rem = Dmtf(mo["RemediationTime"]) ?? det;
                    string proc = (mo["ProcessName"] ?? "").ToString();
                    int status = mo["ThreatStatusID"] == null ? 0 : Convert.ToInt32(mo["ThreatStatusID"]);
                    string[] res = mo["Resources"] as string[] ?? new string[0];
                    foreach (string r in res)
                    {
                        // "file:_H:\backup\a.exe" → 종류 file, 경로 H:\backup\a.exe
                        int sep = r.IndexOf(":_", StringComparison.Ordinal);
                        string type = sep > 0 ? r.Substring(0, sep) : "";
                        string path = sep > 0 ? r.Substring(sep + 2) : r;
                        list.Add(new QuarantineItem
                        {
                            ThreatId = id,
                            Name = string.IsNullOrEmpty(nm.Key) ? Tr.T("(위협 ID ", "(threat ID ") + id + ")" : nm.Key,
                            Severity = nm.Value,
                            Path = path,
                            IsFile = string.Equals(type, "file", StringComparison.OrdinalIgnoreCase),
                            Detected = det,
                            Quarantined = rem,
                            Process = proc,
                            Status = status
                        });
                    }
                }
            }
            list.Sort((a, b) => b.Quarantined.CompareTo(a.Quarantined));
            return list;
        }

        static DateTime? Dmtf(object v)
        {
            try { if (v is string && ((string)v).Length > 0) return ManagementDateTimeConverter.ToDateTime((string)v); } catch { }
            return null;
        }

        // 실제 격리 목록과 대조. 실패하면 InList = null 로 두고 false 반환
        public static bool MarkInList(List<QuarantineItem> items)
        {
            string output;
            int rc;
            try { rc = Run("-Restore -ListAll", out output); } catch { return false; }
            if (rc != 0) return false;
            foreach (var it in items) it.InList = ListContains(output, it.Path);
            return true;
        }

        // MpCmdRun 목록에 경로가 통째로 있는지: "      file:C:\a\test.exe quarantined at ..."
        // 앞은 ':'·공백·줄 처음, 뒤는 공백·줄 끝이어야 함 (test.exe가 test.exe.bak·x\test.exe에 걸리지 않게).
        // 'quarantined at' 문구는 언어마다 다를 수 있어 경계만 봄
        public static bool ListContains(string output, string path)
        {
            if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(path)) return false;
            for (int i = output.IndexOf(path, StringComparison.OrdinalIgnoreCase); i >= 0;
                 i = output.IndexOf(path, i + 1, StringComparison.OrdinalIgnoreCase))
            {
                int end = i + path.Length;
                bool startOk = i == 0 || output[i - 1] == ':' || char.IsWhiteSpace(output[i - 1]);
                bool endOk = end == output.Length || char.IsWhiteSpace(output[end]);
                if (startOk && endOk) return true;
            }
            return false;
        }

        public static void Restore(QuarantineItem it, string toFolder)
        {
            string args = "-Restore -FilePath \"" + it.Path + "\"";
            if (toFolder != null) args += " -Path \"" + toFolder.TrimEnd('\\') + "\"";
            string output;
            int rc = Run(args, out output);
            if (rc != 0)
            {
                string msg = output.Trim();
                if (msg.Length > 400) msg = msg.Substring(0, 400) + "…";
                throw new Exception(Tr.T("MpCmdRun 복원 실패 (코드 ", "MpCmdRun restore failed (code ") + rc + ")" + (msg.Length > 0 ? "\r\n" + msg : ""));
            }
        }

        // Windows 보안 앱의 "장치에서 허용"과 같은 효과: 이 위협 ID를 허용(6)으로 지정
        public static void AllowThreat(long threatId)
        {
            using (var mc = new ManagementClass(Ns, "MSFT_MpPreference", null))
            {
                ManagementBaseObject p = mc.GetMethodParameters("Add");
                p["ThreatIDDefaultAction_Ids"] = new long[] { threatId };
                p["ThreatIDDefaultAction_Actions"] = new byte[] { 6 };
                ManagementBaseObject result = mc.InvokeMethod("Add", p, null);
                if (result != null && result["ReturnValue"] != null && Convert.ToUInt32(result["ReturnValue"]) != 0)
                    throw new Exception(string.Format(Tr.T("위협 허용 등록 실패 (0x{0:X8})", "Failed to allow threat (0x{0:X8})"), Convert.ToUInt32(result["ReturnValue"])));
            }
        }

        public static string MpCmdRunPath()
        {
            try
            {
                string root = @"C:\ProgramData\Microsoft\Windows Defender\Platform";
                if (Directory.Exists(root))
                {
                    string[] dirs = Directory.GetDirectories(root);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    for (int i = dirs.Length - 1; i >= 0; i--)
                    {
                        string p = System.IO.Path.Combine(dirs[i], "MpCmdRun.exe");
                        if (File.Exists(p)) return p;
                    }
                }
            }
            catch { }
            return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe");
        }

        // 기간이 지난 격리 항목은 이 작업이 Windows 자동 유지 관리(유휴·전원 연결 시) 때 지움. 기다리지 않고 바로 실행
        public static void RunCleanupTask()
        {
            int rc = Startup.RunSchtasks(@"/Run /TN ""\Microsoft\Windows\Windows Defender\Windows Defender Cleanup""");
            if (rc != 0) throw new Exception(Tr.T("Windows Defender Cleanup 작업을 실행하지 못했습니다 (코드 ", "Could not run the Windows Defender Cleanup task (code ") + rc + ")");
        }

        static int Run(string args, out string output)
        {
            var psi = new ProcessStartInfo(MpCmdRunPath(), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            try { psi.StandardOutputEncoding = psi.StandardErrorEncoding = Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage); } catch { }
            using (var p = Process.Start(psi))
            {
                string err = null;
                var t = new Thread(() => { err = p.StandardError.ReadToEnd(); }) { IsBackground = true };
                t.Start();
                string o = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(120000)) { try { p.Kill(); } catch { } output = o; return -1; }
                t.Join(2000);
                output = o + (err ?? "");
                return p.ExitCode;
            }
        }

        // 치료가 끝난 상태 (치료됨·격리됨·삭제됨·차단됨)
        public static bool IsRemediated(int status) { return status == 2 || status == 3 || status == 4 || status == 6; }

        public static string StatusText(int s)
        {
            switch (s)
            {
                case 1: return Tr.T("감지됨 (치료 안 됨)", "Detected (not remediated)");
                case 2: return Tr.T("치료됨", "Cleaned");
                case 3: return Tr.T("격리됨", "Quarantined");
                case 4: return Tr.T("삭제됨", "Removed");
                case 5: return Tr.T("허용됨", "Allowed");
                case 6: return Tr.T("차단됨", "Blocked");
                case 102: return Tr.T("격리 실패", "Quarantine failed");
                case 103: return Tr.T("삭제 실패", "Remove failed");
                default: return Tr.T("상태 ", "Status ") + s;
            }
        }

        public static string SeverityText(int s)
        {
            switch (s)
            {
                case 1: return Tr.T("낮음", "Low");
                case 2: return Tr.T("보통", "Moderate");
                case 4: return Tr.T("높음", "High");
                case 5: return Tr.T("심각", "Severe");
                default: return Tr.T("알 수 없음", "Unknown");
            }
        }
    }
}
