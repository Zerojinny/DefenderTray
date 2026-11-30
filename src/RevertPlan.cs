using System;
using System.Collections.Generic;

namespace DefenderTray
{
    // 외부 변경 되돌리기에서 "무엇을 되돌릴지"만 정하는 순수 함수 (실제 변경은 TrayContext.Watch.cs)
    static class RevertPlan
    {
        public static string Key(DefenderChange c)
        {
            return c.Kind + "|" + (c.Value ?? "").TrimEnd('\\');
        }

        // 항목마다 "첫 외부 변경 이전 상태"로 되돌릴 대상을 고름.
        // 추가 후 삭제처럼 여러 번 바뀌어도 첫 변경만 보면 원래 상태를 알 수 있음
        // (첫 변경이 추가였다면 원래는 없었음 → 삭제, 삭제였다면 원래 있었음 → 추가).
        // 그룹 정책 변경은 정책이 다시 적용되므로 되돌리지 않음.
        // 단 revertGpo가 켜져 있으면 도메인 PC가 아닌 곳의 gpedit 제외 추가는 삭제 대상 (악성코드가 Registry.pol에 쓰는 경우 대비)
        public static List<DefenderChange> Exclusions(IEnumerable<DefenderChange> external, bool revertAdd, bool revertRemove, bool revertGpo)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<DefenderChange>();
            foreach (DefenderChange c in external)
            {
                if (!c.IsExclusion || c.Kind == null) continue;
                // shortcut: 정책 키에서 지워진 값은 원래 데이터를 몰라 복구하지 않음, 필요해지면 스냅숏에 데이터도 저장
                if (c.PolicyKey && !c.Added) continue;
                if (!seen.Add(Key(c))) continue;
                bool want = c.Policy ? revertGpo && c.PolicyKey : (c.Added ? revertAdd : revertRemove);
                if (want) result.Add(c);
            }
            return result;
        }

        // ASR 규칙: 규칙마다 첫 외부 변경의 이전 값으로 되돌림. 그룹 정책 변경은 되돌리지 않음
        public static List<DefenderChange> Asr(IEnumerable<DefenderChange> external)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<DefenderChange>();
            foreach (DefenderChange c in external)
                if (c.IsAsr && !c.Policy && c.Kind != null && seen.Add(c.Kind)) result.Add(c);
            return result;
        }

        // 실시간 보호에 대한 마지막 외부 변경이 "꺼짐"인지
        public static bool LastRtpWasOff(IEnumerable<DefenderChange> external)
        {
            DefenderChange last = null;
            foreach (DefenderChange c in external) if (c.IsRtpOn || c.IsRtpOff) last = c;
            return last != null && last.IsRtpOff;
        }
    }
}
