using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace VpnStar
{
    internal sealed class AppSettings
    {
        public string Server = "";
        public string Country = Countries.Smart;
        public string Domain1 = "vipshopstar.com";
        public string Domain2 = "vpshopstar.com";
        public int Mtu = 1200;
        public string Dns1 = "";
        public string Dns2 = "";
        public string Psk = "vpnstar";
        public int SstpPort = 443;
        public int CheckSeconds = 10;          // how fast a dead connection is noticed
        public bool AutoReconnect = true;
        public bool KillSwitch = false;
        public bool Remember = true;
        public Proto DefaultProto = Proto.Smart;
        public string Lang = "fa";

        public AppSettings Clone() { return (AppSettings)MemberwiseClone(); }
    }

    /// <summary>Settings in %APPDATA%\VPNSTAR\settings.ini; the saved login is encrypted with Windows DPAPI.</summary>
    internal static class Store
    {
        private static string Dir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VPNSTAR");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        private static Dictionary<string, string> ReadIni(string file)
        {
            Dictionary<string, string> m = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(file)) return m;
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) m[line.Substring(0, i).Trim()] = line.Substring(i + 1);
                }
            }
            catch (Exception) { }
            return m;
        }

        private static string Get(Dictionary<string, string> m, string k, string def)
        {
            string v;
            return m.TryGetValue(k, out v) ? v : def;
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            Dictionary<string, string> m = ReadIni(Path.Combine(Dir, "settings.ini"));
            s.Server = Get(m, "server", s.Server);
            s.Country = Get(m, "country", s.Country);
            s.Domain1 = Get(m, "domain1", s.Domain1);
            s.Domain2 = Get(m, "domain2", s.Domain2);
            int mtu;
            if (int.TryParse(Get(m, "mtu", ""), out mtu)) s.Mtu = Math.Max(576, Math.Min(1500, mtu));
            s.Dns1 = Get(m, "dns1", s.Dns1);
            s.Dns2 = Get(m, "dns2", s.Dns2);
            s.Psk = Get(m, "psk", s.Psk);
            int checkSeconds;
            if (int.TryParse(Get(m, "checks", ""), out checkSeconds)) s.CheckSeconds = Math.Max(3, Math.Min(120, checkSeconds));
            int sstpPort;
            if (int.TryParse(Get(m, "sstpport", ""), out sstpPort)) s.SstpPort = Math.Max(1, Math.Min(65535, sstpPort));
            s.AutoReconnect = Get(m, "auto", "1") == "1";
            s.KillSwitch = Get(m, "kill", "0") == "1";
            s.Remember = Get(m, "remember", "1") == "1";
            s.Lang = Get(m, "lang", "fa") == "en" ? "en" : "fa";
            Proto p;
            if (Enum.TryParse<Proto>(Get(m, "proto2", "Smart"), out p)) s.DefaultProto = p;
            return s;
        }

        public static void Save(AppSettings s)
        {
            try
            {
                string[] lines = new string[]
                {
                    "server=" + s.Server, "country=" + s.Country, "domain1=" + s.Domain1, "domain2=" + s.Domain2,
                    "mtu=" + s.Mtu, "dns1=" + s.Dns1, "dns2=" + s.Dns2, "psk=" + s.Psk, "sstpport=" + s.SstpPort, "checks=" + s.CheckSeconds,
                    "auto=" + (s.AutoReconnect ? "1" : "0"), "kill=" + (s.KillSwitch ? "1" : "0"),
                    "remember=" + (s.Remember ? "1" : "0"), "lang=" + s.Lang, "proto2=" + s.DefaultProto.ToString()
                };
                File.WriteAllLines(Path.Combine(Dir, "settings.ini"), lines, Encoding.UTF8);
            }
            catch (Exception) { }
        }

        private static string Protect(string s)
        {
            byte[] b = ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(b);
        }

        private static string Unprotect(string s)
        {
            try
            {
                byte[] b = ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(b);
            }
            catch (Exception) { return ""; }
        }

        /// <summary>Returns false when no login has been saved yet.</summary>
        public static bool LoadLogin(out string user, out string pass)
        {
            Dictionary<string, string> m = ReadIni(Path.Combine(Dir, "login.dat"));
            user = Unprotect(Get(m, "u", ""));
            pass = Unprotect(Get(m, "p", ""));
            return m.ContainsKey("u") && m.ContainsKey("p");
        }

        public static void SaveLogin(bool remember, string user, string pass)
        {
            try
            {
                string file = Path.Combine(Dir, "login.dat");
                if (!remember) { if (File.Exists(file)) File.Delete(file); return; }
                File.WriteAllLines(file, new string[] { "u=" + Protect(user ?? ""), "p=" + Protect(pass ?? "") }, Encoding.UTF8);
            }
            catch (Exception) { }
        }
    }
}
