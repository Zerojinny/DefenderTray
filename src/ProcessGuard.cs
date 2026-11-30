using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace DefenderTray
{
    // 트레이 프로세스 보호와 비정상 종료 감지.
    //
    // 1) 프로세스 ACL: 모든 사용자에게 종료·일시 중지·코드 주입 권한을 거부함 (taskkill, 일반 스크립트의 종료 시도 차단).
    //    관리자가 디버그 권한(SeDebugPrivilege)을 켜면 ACL을 건너뛰므로 완전한 보호는 아님 — 강제 종료는 2)로 드러냄.
    // 2) 실행 표시: 실행 중에는 RunState에 "pid|마지막 확인 시각"을 남기고 정상 종료·Windows 종료 때 지움.
    //    다음 실행 때 남아 있으면 지난번에 정상적으로 끝나지 않은 것.
    static class ProcessGuard
    {
        const string Key = "RunState";
        static DateTime lastBeatUtc;

        // PROCESS_TERMINATE | CREATE_THREAD | VM_OPERATION | VM_WRITE | SUSPEND_RESUME
        const int DeniedRights = 0x0001 | 0x0002 | 0x0008 | 0x0020 | 0x0800;

        [DllImport("advapi32.dll")]
        static extern uint SetSecurityInfo(IntPtr handle, int objectType, int securityInfo, IntPtr owner, IntPtr group, IntPtr dacl, IntPtr sacl);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();

        // 성공하면 true
        public static bool Protect()
        {
            try
            {
                string user = WindowsIdentity.GetCurrent().User.Value;
                // 거부를 먼저(정규 순서). SYSTEM·Administrators·현재 사용자에게는 나머지 권한 허용 (작업 관리자 표시 등)
                var sd = new RawSecurityDescriptor("D:(D;;0x" + DeniedRights.ToString("X") + ";;;WD)(A;;0x1FFFFF;;;SY)(A;;0x1FFFFF;;;BA)(A;;0x1FFFFF;;;" + user + ")");
                var bin = new byte[sd.DiscretionaryAcl.BinaryLength];
                sd.DiscretionaryAcl.GetBinaryForm(bin, 0);
                IntPtr p = Marshal.AllocHGlobal(bin.Length);
                try
                {
                    Marshal.Copy(bin, 0, p, bin.Length);
                    // SE_KERNEL_OBJECT = 6, DACL_SECURITY_INFORMATION = 4
                    return SetSecurityInfo(GetCurrentProcess(), 6, 4, IntPtr.Zero, IntPtr.Zero, p, IntPtr.Zero) == 0;
                }
                finally { Marshal.FreeHGlobal(p); }
            }
            catch { return false; }
        }

        // 지난 실행이 정상적으로 끝나지 않았으면 알릴 한 줄, 아니면 null. Start() 전에 부름
        public static DefenderChange CheckPrevious()
        {
            string s = AppSettings.Get(Key);
            DateTime bootUtc = DateTime.UtcNow - TimeSpan.FromMilliseconds(GetTickCount64());
            DateTime beat;
            string text = Describe(s, bootUtc, out beat);
            if (text == null) return null;
            return new DefenderChange { Time = beat.ToLocalTime(), Text = text };
        }

        // state = "pid|마지막 확인(UTC ticks)". 마지막 확인이 이번 부팅 뒤면 Windows가 켜진 채로 끝난 것 → 강제 종료 또는 오류
        internal static string Describe(string state, DateTime bootUtc, out DateTime beatUtc)
        {
            beatUtc = DateTime.MinValue;
            if (string.IsNullOrEmpty(state)) return null;
            string[] p = state.Split('|');
            long ticks;
            if (p.Length < 2 || !long.TryParse(p[1], out ticks)) return null;
            try { beatUtc = new DateTime(ticks, DateTimeKind.Utc); } catch { return null; }
            string when = beatUtc.ToLocalTime().ToString("MM-dd HH:mm");
            return beatUtc > bootUtc
                ? Tr.F("DefenderTray가 강제 종료 또는 오류로 꺼졌습니다 (마지막 확인 {0}, 그 뒤 1분 안에 꺼짐)", "DefenderTray was force-closed or crashed (last seen {0}; it stopped within a minute after that)", when)
                : Tr.F("DefenderTray가 정상적으로 종료되지 않은 채 PC가 꺼졌습니다 (마지막 확인 {0}, 전원 끊김 또는 강제 종료)", "The PC went down without DefenderTray closing normally (last seen {0}; power loss or force-close)", when);
        }

        public static void Start()
        {
            Beat(true);
            // Windows 종료·로그오프는 정상 종료로 봄
            SystemEvents.SessionEnded += (s, e) => MarkClean();
        }

        // 1분에 한 번 마지막 확인 시각을 남김 (레지스트리 쓰기를 줄이려고)
        public static void Beat(bool force)
        {
            DateTime now = DateTime.UtcNow;
            if (!force && now - lastBeatUtc < TimeSpan.FromMinutes(1)) return;
            lastBeatUtc = now;
            AppSettings.Set(Key, Process.GetCurrentProcess().Id + "|" + now.Ticks);
        }

        public static void MarkClean()
        {
            lastBeatUtc = DateTime.MaxValue;   // 이후 Beat가 다시 쓰지 않도록
            AppSettings.Remove(Key);
        }
    }
}
