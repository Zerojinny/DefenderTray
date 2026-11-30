using System;
using System.Collections.Generic;
using System.Management;
using Microsoft.Win32;

namespace DefenderTray
{
    // 공격 표면 감소(ASR) 규칙. 규칙 목록·권장 설정은 PolicyDrop과 같음.
    //   동작 값: 0 = 끔, 1 = 차단, 2 = 감사, 6 = 경고. 목록에 없으면 "관리 안 함"(설정 안 됨)
    //   설정 변경은 이벤트 5007에 "...\Windows Defender Exploit Guard\ASR\Rules\<GUID> = 0x2" 형식으로 남음 (2026-11-30 확인)
    //   1121 = 차단, 1122 = 감사(차단 모드였다면 막았음)
    static class Asr
    {
        const string Ns = @"root\Microsoft\Windows\Defender";
        const string GpoKey = @"SOFTWARE\Policies\Microsoft\Windows Defender\Windows Defender Exploit Guard\ASR\Rules";
        const string MdmKey = @"SOFTWARE\Microsoft\PolicyManager\current\device\Defender";

        // GUID(Microsoft 문서), 한국어, 영어
        public static readonly string[][] Rules =
        {
            new[] { "56a863a9-875e-4185-98a7-b882c64b5ce5", "악용된 취약한 서명 드라이버 차단", "Block abuse of exploited vulnerable signed drivers" },
            new[] { "7674ba52-37eb-4a4f-a9a1-f0f9a1619a2c", "Adobe Reader의 자식 프로세스 생성 차단", "Block Adobe Reader from creating child processes" },
            new[] { "d4f940ab-401b-4efc-aadc-ad5f3c50688a", "Office 앱의 자식 프로세스 생성 차단", "Block all Office applications from creating child processes" },
            new[] { "9e6c4e1f-7d60-472f-ba1a-a39ef669e4b2", "LSASS에서 자격 증명 훔치기 차단", "Block credential stealing from LSASS" },
            new[] { "be9ba2d9-53ea-4cdc-84e5-9b1eeee46550", "메일·웹메일의 실행 파일 차단", "Block executable content from email client and webmail" },
            new[] { "01443614-cd74-433a-b99e-2ecdc07bfc25", "흔하지 않거나 새롭거나 신뢰 목록에 없는 실행 파일 차단", "Block executables unless they meet a prevalence, age, or trusted list criterion" },
            new[] { "5beb7efe-fd9a-4556-801d-275e5ffc04cc", "난독화된 스크립트 실행 차단", "Block execution of potentially obfuscated scripts" },
            new[] { "d3e037e1-3eb8-44c8-a917-57927947596d", "JavaScript·VBScript가 내려받은 실행 파일 실행 차단", "Block JavaScript or VBScript from launching downloaded executable content" },
            new[] { "3b576869-a4ec-4529-8536-b80a7769e899", "Office 앱의 실행 파일 만들기 차단", "Block Office applications from creating executable content" },
            new[] { "75668c1f-73b5-4cf0-bb93-3ecf5cb7cc84", "Office 앱의 다른 프로세스 코드 삽입 차단", "Block Office applications from injecting code into other processes" },
            new[] { "26190899-1602-49e8-8b27-eb1d0a1ce869", "Office 통신 앱의 자식 프로세스 생성 차단", "Block Office communication application from creating child processes" },
            new[] { "e6db77e5-3df2-4cf1-b95a-636979351e5b", "WMI 이벤트 구독을 통한 지속성 차단", "Block persistence through WMI event subscription" },
            new[] { "d1e49aac-8f56-4280-b9ba-993a6d77406c", "PsExec·WMI 명령에서 시작된 프로세스 차단", "Block process creations originating from PSExec and WMI commands" },
            new[] { "33ddedf1-c6e0-47cb-833e-de6133960387", "안전 모드로 다시 시작 차단", "Block rebooting machine in Safe Mode" },
            new[] { "b2b3f03d-6a65-4f7b-a9c7-1c7ef74a9ba4", "USB에서 실행되는 신뢰할 수 없는·서명 없는 프로세스 차단", "Block untrusted and unsigned processes that run from USB" },
            new[] { "c0033c00-d16d-4114-a5a0-dc9b3a7d2ceb", "복사되거나 위장한 시스템 도구 사용 차단", "Block use of copied or impersonated system tools" },
            new[] { "a8f5898e-1dc8-49a9-9878-85004b8a61e6", "서버의 웹 셸 생성 차단", "Block webshell creation for servers" },
            new[] { "92e97fa1-2edb-4476-bdd6-9dd0b4dddc7b", "Office 매크로의 Win32 API 호출 차단", "Block Win32 API calls from Office macros" },
            new[] { "c1db55ab-c21a-4637-bb3f-a12568109d35", "랜섬웨어 고급 보호 사용", "Use advanced protection against ransomware" },
        };

        // 권장 설정 (USB 바이러스 대비): USB의 서명 없는 실행 파일, 복사한 시스템 도구(printui.exe 사이드로딩 등)
        public static readonly string[] Preset = { "b2b3f03d-6a65-4f7b-a9c7-1c7ef74a9ba4", "c0033c00-d16d-4114-a5a0-dc9b3a7d2ceb" };

        public const int Off = 0, Block = 1, Audit = 2, Warn = 6;
        public static readonly int[] Modes = { Off, Audit, Warn, Block };

        public static string Name(string id)
        {
            foreach (string[] r in Rules)
                if (string.Equals(r[0], id, StringComparison.OrdinalIgnoreCase)) return Tr.T(r[1], r[2]);
            return id;
        }

        public static string ModeName(int? action)
        {
            if (!action.HasValue) return Tr.T("관리 안 함", "Not configured");
            switch (action.Value)
            {
                case Off: return Tr.T("끔", "Off");
                case Block: return Tr.T("차단", "Block");
                case Audit: return Tr.T("감사", "Audit");
                case Warn: return Tr.T("경고", "Warn");
                default: return action.Value.ToString();
            }
        }

        // 알림·기록에 쓰는 한 줄
        public static string Describe(string id, int? before, int? after)
        {
            return Tr.F("ASR 규칙 \"{0}\": ", "ASR rule \"{0}\": ", Name(id)) + ModeName(before) + " → " + ModeName(after);
        }

        // 지금 설정된 규칙 (GUID 소문자 → 동작)
        public static Dictionary<string, int> Get() { return TryGet() ?? new Dictionary<string, int>(); }

        // 읽지 못하면 null (설정 없음과 구분: 기본값 적용이 기존 규칙을 덮어쓰지 않도록)
        public static Dictionary<string, int> TryGet()
        {
            var r = new Dictionary<string, int>();
            var p = Defender.ReadProps("MSFT_MpPreference", "AttackSurfaceReductionRules_Ids", "AttackSurfaceReductionRules_Actions");
            if (!p.ContainsKey("AttackSurfaceReductionRules_Ids")) return null;
            object ids, acts;
            p.TryGetValue("AttackSurfaceReductionRules_Ids", out ids);
            p.TryGetValue("AttackSurfaceReductionRules_Actions", out acts);
            var ia = ids as string[];
            var aa = acts as Array;
            if (ia == null || aa == null) return r;
            for (int i = 0; i < ia.Length && i < aa.Length; i++)
            {
                if (string.IsNullOrEmpty(ia[i])) continue;
                try { r[ia[i].Trim().Trim('{', '}').ToLowerInvariant()] = Convert.ToInt32(aa.GetValue(i)); } catch { }
            }
            return r;
        }

        // action = null 이면 규칙을 지움 (관리 안 함)
        public static void Set(string id, int? action, int? before)
        {
            SelfChanges.Record("asr", id, action.HasValue ? action.Value.ToString() : "");
            string line = Describe(id, before, action);
            try
            {
                string method = action.HasValue ? "Add" : "Remove";
                using (var mc = new ManagementClass(Ns, "MSFT_MpPreference", null))
                {
                    ManagementBaseObject inParams = mc.GetMethodParameters(method);
                    inParams["AttackSurfaceReductionRules_Ids"] = new string[] { id };
                    if (action.HasValue) inParams["AttackSurfaceReductionRules_Actions"] = new byte[] { (byte)action.Value };
                    ManagementBaseObject result = mc.InvokeMethod(method, inParams, null);
                    if (result != null && result["ReturnValue"] != null)
                    {
                        uint rv = Convert.ToUInt32(result["ReturnValue"]);
                        if (rv != 0) throw new Exception(string.Format(Tr.T("MSFT_MpPreference.{0} 실패 (0x{1:X8})", "MSFT_MpPreference.{0} failed (0x{1:X8})"), method, rv));
                    }
                }
                ActivityLog.Write(ActivityLog.Internal, line);
            }
            catch (Exception ex)
            {
                ActivityLog.Write(ActivityLog.Failed, line + " — " + ex.Message);
                throw;
            }
        }

        // 그룹 정책·MDM이 이 규칙을 정했으면 그 출처, 아니면 null (정책 값이 로컬 설정보다 우선)
        public static string LockedBy(string id)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(GpoKey))
                    if (k != null)
                        foreach (string n in k.GetValueNames())
                            if (string.Equals(n.Trim('{', '}'), id, StringComparison.OrdinalIgnoreCase)) return Tr.T("그룹 정책", "Group Policy");
                using (var k = Registry.LocalMachine.OpenSubKey(MdmKey))
                {
                    string v = k == null ? null : k.GetValue("AttackSurfaceReductionRules") as string;
                    if (v != null && v.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0) return Tr.T("MDM(Intune 등)", "MDM (Intune, etc.)");
                }
            }
            catch { }
            return null;
        }

        // 5007 레지스트리 문자열 "...\ASR\Rules\<GUID> = 0x2" → id, 동작. 정책 경로면 policy = true
        internal static bool Parse(string reg, out string id, out int action, out bool policy)
        {
            id = null; action = 0; policy = false;
            const string marker = @"\ASR\Rules\";
            int i = reg.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return false;
            int pol = reg.IndexOf(@"\Policies\", StringComparison.OrdinalIgnoreCase);
            policy = pol >= 0 && pol < i;
            string rest = reg.Substring(i + marker.Length);
            int eq = rest.LastIndexOf(" = ", StringComparison.Ordinal);
            if (eq <= 0) return false;
            id = rest.Substring(0, eq).Trim().Trim('{', '}').ToLowerInvariant();
            string v = rest.Substring(eq + 3).Trim();
            try { action = v.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt32(v.Substring(2), 16) : int.Parse(v); }
            catch { return false; }
            return id.Length > 0;
        }

        // 처음 실행할 때 기본값: 권장 규칙 중 아직 설정 안 된 것만 감사로. 나머지와 이미 설정된 규칙은 그대로
        public static List<string> DefaultsToApply(IDictionary<string, int> current, Func<string, string> lockedBy)
        {
            var r = new List<string>();
            foreach (string id in Preset)
                if (!current.ContainsKey(id) && lockedBy(id) == null) r.Add(id);
            return r;
        }

        const string DefaultsKey = "AsrDefaultsApplied";

        // 한 번만 적용. 넣은 규칙 설명을 돌려줌 (없으면 빈 목록). 실패하면 다음 실행 때 다시 시도
        public static List<string> ApplyDefaultsOnce()
        {
            var done = new List<string>();
            if (AppSettings.Get(DefaultsKey) == "1") return done;
            Dictionary<string, int> cur = TryGet();
            if (cur == null) return done;
            foreach (string id in DefaultsToApply(cur, LockedBy))
            {
                try { Set(id, Audit, null); done.Add(Describe(id, null, Audit)); }
                catch { return done; }
            }
            AppSettings.Set(DefaultsKey, "1");
            return done;
        }
    }
}
