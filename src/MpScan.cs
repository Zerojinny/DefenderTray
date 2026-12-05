using System;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace DefenderTray
{
    // MpClient.dll로 검사해 진행 상황(Defender의 진행률·검사한 파일 수·현재 파일·위협 수)을 받음.
    //   MPCALLBACK_INFO와 콜백 형식은 문서에 없어 2026-12-06 실측: { 콜백, UserParam }, HRESULT cb(ULONGLONG UserParam, MPCALLBACK_DATA*)
    //   알림 값도 문서의 MPNOTIFY와 다름: 0x4001 시작, 0x4004 취소됨, 0x4005 끝(hResult = 결과), 0x4006 진행, 0x4008 위협 발견
    //   폴더는 Scheme "folder"("dir"은 0x8050800C), 파일은 "file"
    //   이 API는 발견만 하고 치료하지 않음 → 위협이 있으면 MSFT_MpThreat.Remove (WMI 검사와 같은 기본 동작)
    //   구조체 위치는 x64 기준이라 32비트 프로세스에서는 쓰지 않음 (Available = false → WMI 검사)
    sealed class MpScan
    {
        const int Async = 1, Progress = 2;
        const int NotifyDone = 0x4005, NotifyProgress = 0x4006, NotifyThreat = 0x4008;
        const int TypeScan = 3;
        const uint Cancelled = 0x80508018;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Callback(long userParam, IntPtr data);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
        [DllImport("MpClient.dll")] static extern int MpManagerOpen(uint flags, out IntPtr handle);
        [DllImport("MpClient.dll")] static extern int MpScanStart(IntPtr handle, int type, uint options, IntPtr resources, IntPtr callbackInfo, out IntPtr scan);
        [DllImport("MpClient.dll")] static extern int MpScanControl(IntPtr scan, int control);
        [DllImport("MpClient.dll")] static extern int MpHandleClose(IntPtr handle);

        static readonly bool loaded = Load();

        static bool Load()
        {
            if (IntPtr.Size != 8) return false;
            string dll = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpClient.dll");
            return File.Exists(dll) && LoadLibrary(dll) != IntPtr.Zero;
        }

        public static bool Available { get { return loaded; } }

        // 콜백 스레드가 쓰고 화면 타이머가 읽음 (정확한 동기화는 필요 없음)
        public volatile int Ppm;
        public long Files;
        public volatile int Threats;
        public volatile string Current;
        readonly System.Collections.Generic.List<string> found = new System.Collections.Generic.List<string>();

        // 위협이 발견된 경로 (압축 파일 안이면 "a.zip->b.exe")
        public string[] Found { get { lock (found) return found.ToArray(); } }

        readonly Callback keep;   // 검사 중 GC 되지 않도록
        readonly ManualResetEvent done = new ManualResetEvent(false);
        volatile bool abort;
        IntPtr scanHandle;
        int result;

        public MpScan() { keep = OnCallback; }

        // 검사가 끝날 때까지 기다림. 취소되면 false, 실패하면 예외. type: 1 빠른, 2 전체, 3 경로(path)
        public bool Run(int type, string path)
        {
            if (!Available) throw new InvalidOperationException("MpClient.dll");
            Ppm = 0; Threats = 0; Interlocked.Exchange(ref Files, 0); Current = null; result = 0; done.Reset(); lock (found) found.Clear();
            IntPtr mgr = IntPtr.Zero, info = IntPtr.Zero, res = IntPtr.Zero, ri = IntPtr.Zero, scheme = IntPtr.Zero, p = IntPtr.Zero;
            try
            {
                Check(MpManagerOpen(0, out mgr), "MpManagerOpen");
                if (type == 3)
                {
                    scheme = Marshal.StringToHGlobalUni(Directory.Exists(path) ? "folder" : "file");
                    p = Marshal.StringToHGlobalUni(path);
                    ri = Marshal.AllocHGlobal(24);              // MPRESOURCE_INFO { Scheme, Path, Class }
                    Marshal.WriteIntPtr(ri, 0, scheme);
                    Marshal.WriteIntPtr(ri, 8, p);
                    Marshal.WriteInt64(ri, 16, 0);
                    res = Marshal.AllocHGlobal(16);             // MPSCAN_RESOURCES { Count, pList }
                    Marshal.WriteInt64(res, 0, 1);
                    Marshal.WriteIntPtr(res, 8, ri);
                }
                info = Marshal.AllocHGlobal(16);
                Marshal.WriteIntPtr(info, 0, Marshal.GetFunctionPointerForDelegate(keep));
                Marshal.WriteInt64(info, 8, 0);
                IntPtr h;
                Check(MpScanStart(mgr, type, Async | Progress, res, info, out h), "MpScanStart");
                scanHandle = h;
                if (abort) MpScanControl(h, 0);
                done.WaitOne();
                if ((uint)result == Cancelled || abort) return false;
                Check(result, Tr.T("검사", "Scan"));
                return true;
            }
            finally
            {
                IntPtr h = scanHandle; scanHandle = IntPtr.Zero;
                if (h != IntPtr.Zero) MpHandleClose(h);
                if (mgr != IntPtr.Zero) MpHandleClose(mgr);
                foreach (IntPtr x in new[] { info, res, ri, scheme, p }) if (x != IntPtr.Zero) Marshal.FreeHGlobal(x);
                if (Threats > 0) RemoveThreats();
            }
        }

        public void Abort()
        {
            abort = true;
            IntPtr h = scanHandle;
            if (h != IntPtr.Zero) MpScanControl(h, 0);
        }

        int OnCallback(long userParam, IntPtr d)
        {
            try
            {
                int notify = Marshal.ReadInt32(d, 0);
                if (Marshal.ReadInt32(d, 16) != TypeScan) return 0;
                IntPtr sd = Marshal.ReadIntPtr(d, 24);          // MPSCAN_DATA*
                if (sd != IntPtr.Zero)
                {
                    // { ScanType, ResourceInfo*, ResourceStats { PPMProgress, ProcessCount, FileCount, ... }, ThreatStats { ThreatCount, ... } }
                    int threats = Marshal.ReadInt32(sd, 88);
                    if (threats > Threats) Threats = threats;
                    // 시작·취소 알림은 0으로 옴 → 늘어날 때만 반영 (끝 알림에는 최종 값)
                    long files = Marshal.ReadInt64(sd, 32);
                    int ppm = Marshal.ReadInt32(sd, 16);
                    if (files > Interlocked.Read(ref Files)) Interlocked.Exchange(ref Files, files);
                    if (ppm > Ppm) Ppm = ppm;
                    if (notify == NotifyProgress || notify == NotifyThreat)
                    {
                        IntPtr ri = Marshal.ReadIntPtr(sd, 8);
                        IntPtr path = ri == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(ri, 8);
                        if (path != IntPtr.Zero) Current = Marshal.PtrToStringUni(path);
                        if (notify == NotifyThreat && path != IntPtr.Zero)
                            lock (found) if (!found.Contains(Current)) found.Add(Current);
                    }
                    if (notify == NotifyThreat && Threats == 0) Threats = 1;
                }
                // 취소해도 끝 알림이 hResult = 0x80508018로 옴
                if (notify == NotifyDone) { result = Marshal.ReadInt32(d, 4); done.Set(); }
            }
            catch { }
            return 0;
        }

        static void Check(int hr, string what)
        {
            if (hr < 0) throw new Exception(string.Format(Tr.T("{0} 실패 (0x{1:X8})", "{0} failed (0x{1:X8})"), what, hr));
        }

        // 발견된 위협에 기본 동작(격리 등) 적용 = Remove-MpThreat
        static void RemoveThreats()
        {
            try
            {
                using (var mc = new ManagementClass(@"root\Microsoft\Windows\Defender", "MSFT_MpThreat", null))
                    mc.InvokeMethod("Remove", mc.GetMethodParameters("Remove"), null);
            }
            catch (Exception ex) { ActivityLog.Write(ActivityLog.Failed, Tr.T("발견된 위협 치료 — ", "Remediating found threats — ") + ex.Message); }
        }
    }
}
