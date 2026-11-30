using System;
using System.Collections.Generic;
using System.Management;
using Microsoft.Win32;

namespace DefenderTray
{
    // 정책 레지스트리(HKLM\SOFTWARE\Policies\...\Exclusions)에 직접 쓴 제외를 감시.
    // 일부 설치 프로그램이 이 키에 바로 값을 쓰는데, 이때 Defender는 이벤트(5007)를 남기지 않음
    // (2026-11-30 C:\WMV 설치에서 확인) → 이벤트 로그 대신 키 내용을 이전 목록과 비교해 찾음.
    static class PolicyExclusionWatch
    {
        public const string Root = @"SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions";
        static readonly string[] Kinds = { "Paths", "Processes", "Extensions", "IpAddresses" };
        const string SnapshotKey = "PolicyExclusionSnapshot";

        // "Kind|값" 목록
        public static List<string> ReadKey()
        {
            var r = new List<string>();
            foreach (string kind in Kinds)
                using (var k = Registry.LocalMachine.OpenSubKey(Root + "\\" + kind))
                    if (k != null)
                        foreach (string v in k.GetValueNames())
                            if (v.Length > 0) r.Add(kind + "|" + v);
            return r;
        }

        // 이전 목록과 비교. added/removed는 "Kind|값"
        public static void Diff(ICollection<string> before, ICollection<string> now, List<string> added, List<string> removed)
        {
            var b = new HashSet<string>(before, StringComparer.OrdinalIgnoreCase);
            var n = new HashSet<string>(now, StringComparer.OrdinalIgnoreCase);
            foreach (string s in now) if (!b.Contains(s)) added.Add(s);
            foreach (string s in before) if (!n.Contains(s)) removed.Add(s);
        }

        static bool? domain;
        static bool DomainJoined()
        {
            if (!domain.HasValue)
            {
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT PartOfDomain FROM Win32_ComputerSystem"))
                        foreach (ManagementObject mo in s.Get()) { domain = mo["PartOfDomain"] is bool && (bool)mo["PartOfDomain"]; break; }
                }
                catch { }
                if (!domain.HasValue) domain = true;   // 모르면 정책으로 보고 되돌리지 않음 (안전한 쪽)
            }
            return domain.Value;
        }

        // 지난번 확인 뒤로 바뀐 정책 키 제외.
        // 처음 실행: 도메인 PC면 기준점만 잡음. 아니면 빈 목록을 기준으로 삼아, 이미 프로그램이 써 둔 항목도 한 번 알림
        public static List<DefenderChange> ReadNew()
        {
            var result = new List<DefenderChange>();
            List<string> now = ReadKey();
            string[] saved = AppSettings.GetLines(SnapshotKey);
            if (saved == null && DomainJoined()) { AppSettings.SetLines(SnapshotKey, now.ToArray()); return result; }

            var added = new List<string>();
            var removed = new List<string>();
            Diff(saved ?? new string[0], now, added, removed);
            if (added.Count == 0 && removed.Count == 0)
            {
                if (saved == null) AppSettings.SetLines(SnapshotKey, now.ToArray());
                return result;
            }

            DateTime t = DateTime.Now;
            foreach (string s in added) result.Add(Make(s, true, t));
            foreach (string s in removed) result.Add(Make(s, false, t));
            result.RemoveAll(c => c == null);
            AppSettings.SetLines(SnapshotKey, now.ToArray());
            return result;
        }

        static DefenderChange Make(string entry, bool added, DateTime t)
        {
            int bar = entry.IndexOf('|');
            string kind = entry.Substring(0, bar), value = entry.Substring(bar + 1);
            int pid;
            // 이 프로그램이 되돌리며 지운 값이면 알리지 않음
            if (SelfChanges.IsMine(t.ToUniversalTime(), added ? "add" : "remove", kind, value, out pid)) return null;

            // gpedit(로컬 그룹 정책)나 도메인 정책이면 정책 변경, 아니면 프로그램이 레지스트리에 직접 쓴 것.
            // 도메인 정책은 다시 내려오므로 이 프로그램이 지울 수 없는 것으로 봄(PolicyKey = false)
            bool domainPc = DomainJoined();
            bool gpo = domainPc || LocalGpo.GetValue(Root + "\\" + kind, value) != null;
            return new DefenderChange
            {
                Time = t,
                IsExclusion = true,
                Kind = kind,
                Value = value,
                Added = added,
                Policy = gpo,
                PolicyKey = !domainPc,
                Text = DefenderWatch.Describe(kind, added, value) +
                       (gpo ? Tr.T(" (그룹 정책)", " (Group Policy)") : Tr.T(" (정책 레지스트리에 직접 기록)", " (written directly to the policy registry)"))
            };
        }

        // 정책 키 값을 지움 (되돌리기용). gpedit 항목이면 Registry.pol에서도 빼서(백업 후) gpupdate로 되살아나지 않게 함
        public static void Remove(string kind, string value)
        {
            SelfChanges.Record("remove", kind, value);
            string key = Root + "\\" + kind;
            if (LocalGpo.GetValue(key, value) != null) LocalGpo.SetValue(key, value, null);
            else
                using (var k = Registry.LocalMachine.OpenSubKey(key, true))
                    if (k != null) k.DeleteValue(value, false);
            ActivityLog.Write(ActivityLog.Internal, DefenderWatch.Describe(kind, false, value) + Tr.T(" (정책 레지스트리)", " (policy registry)"));
        }
    }
}
