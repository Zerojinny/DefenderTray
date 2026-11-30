using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace DefenderTray
{
    // GitHub 릴리스 자동 업데이트.
    //   - 최신 버전: https://github.com/<repo>/releases/latest 의 리디렉션 주소에서 태그를 읽음 (API를 쓰지 않아 IP당 호출 제한이 없음)
    //   - 검증: SHA256SUMS.txt.sig(RSA-3072, SHA-256, base64)를 아래 공개 키로 확인한 뒤, SHA256SUMS.txt의 해시로 설치판을 확인.
    //     서명은 개발자 PC의 개인 키로 tools\sign-release.ps1이 만듦 → GitHub 계정이 털려도 가짜 업데이트는 설치되지 않음.
    //     서명이 아직 없는 릴리스는 없는 것으로 봄.
    //   - 설치판은 관리자만 쓸 수 있는 폴더에 받고, 확인한 뒤 실행할 때까지 쓰기를 막은 채로 열어 둠 (확인 후 바꿔치기 방지)
    class UpdateInfo
    {
        public Version Version;
        public string Tag, SetupName, SetupSha256;
    }

    static class Updater
    {
        const string Repo = "Zerojinny/DefenderTray";
        public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
        const string PublicKey = "<RSAKeyValue><Modulus>1urxy+qumB163TTMOWXKtGHFSJvbhuHv3ZKA+OVw1J/8cDZb3WfkCMX9SShzhW5OoWiFOeHeVZbhyc9tPXUb+/Hc+mr+J21sfxSDhM9P5ifccO9Q1WDk/T3pU9/XaE/PlfPOm7EZyFVCewRDapFazsjA5s/27V7R8jiOI7NjWDZkcVq0Lb2VN2+mX6dCupDh3O2qDwVlx/PB2nTrkRIAd8XiVgbqZJR7usv0SvR9M9Mz2BLJC/djObgzaa0edJ0VMzt4kn+TNP29mPzAWYlV6jSl2LsdxM0onJFN7ZqVtEgMY8E/1JCQCjR/iBDN9TkeBer2ArPRjYPX3Rj1ivCFsHCWiqB0uZZXYYdHgMzEZhhGeE5WtnOEK2aSrPc7XmsR8Np/hmQ+Vc5co1rK4rXEENTAYNt/ITHsnezVbhecoUI9woLxAHhuUJcOs3ol28TF5+EIYnlYwp0ewqDpof4mHF5qPMNNEXO1LGw9/GNB3GuNZjJNnmi+RA2vjhFyjwTh</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        const int MaxSetupBytes = 64 * 1024 * 1024;

        public static bool AutoCheck
        {
            get { return AppSettings.Get("UpdateAutoCheck") != "0"; }
            set { AppSettings.Set("UpdateAutoCheck", value ? "1" : "0"); }
        }

        public static Version Current { get { return ParseTag(AppInfo.Version); } }

        // 설치판이면 자동 설치, 포터블판이면 릴리스 페이지만 엶
        public static bool Installed { get { return Program.UninstallerPath() != null; } }

        static HttpWebRequest Request(string url)
        {
            // .NET 4 기본값에는 TLS 1.2가 없음 (GitHub는 TLS 1.2 이상만 받음)
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "DefenderTray/" + AppInfo.Version;
            r.Timeout = 30000;
            r.ReadWriteTimeout = 60000;
            return r;
        }

        static string LatestTag()
        {
            HttpWebRequest r = Request(ReleasesPage);
            // HEAD는 .NET 4에서 "연결이 닫혔습니다"로 실패해 GET을 쓰되 리디렉션은 따라가지 않음 (본문은 읽지 않음)
            r.AllowAutoRedirect = false;
            r.KeepAlive = false;
            using (var resp = (HttpWebResponse)r.GetResponse())
            {
                string loc = resp.Headers["Location"] ?? "";
                int i = loc.LastIndexOf("/tag/", StringComparison.Ordinal);
                return i < 0 ? null : Uri.UnescapeDataString(loc.Substring(i + 5));
            }
        }

        static byte[] Download(string url, int maxBytes)
        {
            using (var resp = Request(url).GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[81920];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > maxBytes) throw new Exception(Tr.T("내려받은 파일이 너무 큽니다", "The download is too large"));
                }
                return ms.ToArray();
            }
        }

        static string AssetUrl(string tag, string name)
        {
            return "https://github.com/" + Repo + "/releases/download/" + Uri.EscapeDataString(tag) + "/" + Uri.EscapeDataString(name);
        }

        // 더 새 버전이 있고 서명이 확인되면 그 정보, 아니면 null. 네트워크 오류는 예외
        public static UpdateInfo Check()
        {
            string tag = LatestTag();
            Version v = ParseTag(tag);
            if (v == null || Current == null || v <= Current) return null;
            byte[] sums, sig;
            try
            {
                sums = Download(AssetUrl(tag, "SHA256SUMS.txt"), 64 * 1024);
                sig = Download(AssetUrl(tag, "SHA256SUMS.txt.sig"), 64 * 1024);
            }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                if (hr != null && hr.StatusCode == HttpStatusCode.NotFound) return null;   // 아직 서명 전
                throw;
            }
            if (!Verify(sums, sig, PublicKey)) throw new Exception(Tr.T("업데이트 서명이 올바르지 않아 무시합니다", "The update signature is invalid, so the update was ignored"));
            string name = "DefenderTray-" + v.ToString(3) + "-setup.exe";
            string hash = FindHash(Encoding.UTF8.GetString(sums), name);
            if (hash == null) throw new Exception(Tr.T("체크섬 목록에 설치판이 없습니다", "The installer is missing from the checksum list"));
            return new UpdateInfo { Version = v, Tag = tag, SetupName = name, SetupSha256 = hash };
        }

        // 받아서 해시를 확인한 설치판 경로. lockStream을 닫기 전까지 파일을 바꿀 수 없음 (실행한 뒤 닫을 것)
        public static string DownloadSetup(UpdateInfo u, out FileStream lockStream)
        {
            string dir = UpdateDir();
            foreach (string old in Directory.GetFiles(dir)) try { File.Delete(old); } catch { }
            string path = Path.Combine(dir, u.SetupName);
            byte[] data = Download(AssetUrl(u.Tag, u.SetupName), MaxSetupBytes);
            File.WriteAllBytes(path, data);
            lockStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            string actual;
            using (var sha = SHA256.Create()) actual = Hex(sha.ComputeHash(lockStream));
            if (!string.Equals(actual, u.SetupSha256, StringComparison.OrdinalIgnoreCase))
            {
                lockStream.Dispose();
                lockStream = null;
                try { File.Delete(path); } catch { }
                throw new Exception(Tr.T("내려받은 설치판의 해시가 맞지 않습니다", "The downloaded installer's hash does not match"));
            }
            return path;
        }

        // 설치 폴더(기본 Program Files\DefenderTray)\update — 관리자만 쓸 수 있는 곳.
        // ProgramData·TEMP는 일반 사용자가 폴더를 먼저 만들거나 정션으로 바꿔치기할 수 있어 쓰지 않음
        static string UpdateDir()
        {
            string dir = Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "update");
            Directory.CreateDirectory(dir);
            if ((new DirectoryInfo(dir).Attributes & FileAttributes.ReparsePoint) != 0) throw new Exception(Tr.T("업데이트 폴더가 다른 곳을 가리키고 있어 중단합니다", "The update folder points elsewhere, so the update was stopped"));
            return dir;
        }

        internal static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string t = tag.Trim().TrimStart('v', 'V');
            Version v;
            if (!Version.TryParse(t, out v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        internal static bool Verify(byte[] data, byte[] sigBase64, string publicKeyXml)
        {
            if (string.IsNullOrEmpty(publicKeyXml)) return false;
            try
            {
                byte[] sig = Convert.FromBase64String(Encoding.ASCII.GetString(sigBase64).Trim());
                using (var rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(publicKeyXml);
                    return rsa.VerifyData(data, "SHA256", sig);
                }
            }
            catch { return false; }
        }

        // SHA256SUMS.txt 형식: "<64자리 해시>  <파일 이름>"
        internal static string FindHash(string sums, string fileName)
        {
            foreach (string raw in sums.Split('\n'))
            {
                string line = raw.Trim();
                int sp = line.IndexOf(' ');
                if (sp != 64) continue;
                string name = line.Substring(sp).Trim().TrimStart('*');
                if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase)) return line.Substring(0, 64);
            }
            return null;
        }

        static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }
    }
}
