using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace VpnStar
{
    /// <summary>
    /// Uses the VPN client that is built into Windows (RAS): L2TP/IPsec with a pre-shared key.
    /// Works on Windows 7 .. 11, 32 and 64 bit.
    /// </summary>
    internal static class Vpn
    {
        public const string ProfileName = "VPNSTAR";

        private static Process dialProcess;
        private static readonly object DialGate = new object();
        private static int? hasCmdlet;

        // ------------------------------------------------------------------ process helpers

        private static string Quote(string s)
        {
            StringBuilder sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in s)
            {
                if (c == '\\') { bs++; }
                else if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; }
                else { sb.Append('\\', bs); bs = 0; sb.Append(c); }
            }
            sb.Append('\\', bs * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static int Run(string file, string args, int timeoutMs, out string output, bool track)
        {
            ProcessStartInfo psi = new ProcessStartInfo(file, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            StringBuilder sb = new StringBuilder();
            using (Process p = Process.Start(psi))
            {
                if (track) lock (DialGate) { dialProcess = p; }
                p.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) { sb.AppendLine(e.Data); } };
                p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) { sb.AppendLine(e.Data); } };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                bool done = p.WaitForExit(timeoutMs);
                if (!done)
                {
                    try { p.Kill(); } catch (Exception) { }
                    output = sb.ToString();
                    if (track) lock (DialGate) { dialProcess = null; }
                    return -1;
                }
                p.WaitForExit();
                if (track) lock (DialGate) { dialProcess = null; }
                lock (sb) { output = sb.ToString(); }
                return p.ExitCode;
            }
        }

        public static int Run(string file, string args, int timeoutMs, out string output)
        {
            return Run(file, args, timeoutMs, out output, false);
        }

        private static int PowerShell(string command, out string output)
        {
            string args = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" +
                          "$ErrorActionPreference='Stop'; " + command.Replace("\"", "\\\"") + "\"";
            return Run("powershell.exe", args, 60000, out output, false);
        }

        private static string PsQuote(string s) { return "'" + s.Replace("'", "''") + "'"; }

        private static string FirstLine(string text)
        {
            string t = (text ?? "").Trim();
            int i = t.IndexOfAny(new char[] { '\r', '\n' });
            if (i > 0) t = t.Substring(0, i).Trim();
            return t.Length > 220 ? t.Substring(0, 220) : t;
        }

        // ------------------------------------------------------------------ profile

        private static bool HasCmdlet()
        {
            if (hasCmdlet.HasValue) return hasCmdlet.Value == 1;
            string o;
            int rc = -1;
            try
            {
                rc = PowerShell("if (Get-Command Add-VpnConnection -ErrorAction SilentlyContinue) { exit 0 } else { exit 1 }", out o);
            }
            catch (Exception) { }
            hasCmdlet = rc == 0 ? 1 : 0;
            return rc == 0;
        }

        /// <summary>Creates (or replaces) the "VPNSTAR" L2TP/IPsec connection pointing at the server address.</summary>
        public static void CreateProfile(string serverAddress, string psk)
        {
            Hangup();
            if (HasCmdlet())
            {
                string name = PsQuote(ProfileName);
                string settings = " -ServerAddress " + PsQuote(serverAddress) +
                                  " -TunnelType L2tp -L2tpPsk " + PsQuote(psk) +
                                  " -AuthenticationMethod MSChapv2 -EncryptionLevel Optional -Force";
                // "Add-VpnConnection -Force" does NOT replace an existing profile, so remove it first
                // (a profile from an earlier run or version may still exist).
                string cmd = "$ErrorActionPreference='SilentlyContinue'; Remove-VpnConnection -Name " + name + " -Force; " +
                             "$ErrorActionPreference='Stop'; Add-VpnConnection -Name " + name + settings;
                string o;
                int rc = PowerShell(cmd, out o);
                if (rc != 0 && o.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // could not remove it: update the existing profile instead
                    rc = PowerShell("Set-VpnConnection -Name " + name + settings, out o);
                }
                if (rc != 0) throw new IOException("Could not create the VPN connection: " + FirstLine(o));
            }
            else
            {
                WritePhonebook(serverAddress);
                SetPresharedKey(psk);
            }
        }

        /// <summary>Creates (or replaces) the "VPNSTAR" SSTP connection. The server NAME must be used (certificate check).</summary>
        public static void CreateProfileSstp(string host, int port)
        {
            Hangup();
            // a custom port is given to Windows as "name:port"; the certificate is still checked against the name
            string target = port == 443 ? host : host + ":" + port;
            if (HasCmdlet())
            {
                string name = PsQuote(ProfileName);
                string settings = " -ServerAddress " + PsQuote(target) +
                                  " -TunnelType Sstp -AuthenticationMethod MSChapv2 -EncryptionLevel Optional -Force";
                string cmd = "$ErrorActionPreference='SilentlyContinue'; Remove-VpnConnection -Name " + name + " -Force; " +
                             "$ErrorActionPreference='Stop'; Add-VpnConnection -Name " + name + settings;
                string o;
                int rc = PowerShell(cmd, out o);
                if (rc != 0 && o.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0)
                    rc = PowerShell("Set-VpnConnection -Name " + name + settings, out o);
                if (rc != 0) throw new IOException("Could not create the VPN connection: " + FirstLine(o));
            }
            else
            {
                WritePhonebookSstp(target);
            }
        }

        // Windows 7 / 8 without the PowerShell VPN cmdlets: SSTP phonebook entry (VpnStrategy 5 = SSTP only).
        private static void WritePhonebookSstp(string server)
        {
            string path = PhonebookPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string existing = File.Exists(path) ? File.ReadAllText(path, Encoding.Default) : "";
            existing = new Regex(@"^\[" + ProfileName + @"\][\s\S]*?(?=^\[|\z)", RegexOptions.Multiline).Replace(existing, "");
            string[] section = new string[]
            {
                "[" + ProfileName + "]",
                "Encoding=1", "PBVersion=3", "Type=2", "AutoLogon=0", "UseRasCredentials=1",
                "VpnStrategy=5", "ExcludedProtocols=8", "LcpExtensions=1", "DataEncryption=8", "SwCompress=0",
                "NegotiateMultilinkAlways=0", "SkipNwcWarning=0", "SkipDownLevelDialog=0", "SkipDoubleDialDialog=0",
                "DialMode=1", "OverridePref=15", "RedialAttempts=0", "RedialSeconds=60", "IdleDisconnectSeconds=0",
                "RedialOnLinkFailure=0", "CallbackMode=0", "AuthenticateServer=0", "ShareMsFilePrint=0",
                "BindMsNetClient=0", "SharedPhoneNumbers=0", "GlobalDeviceSettings=0",
                "MEDIA=rastapi", "DEVICE=vpn", "Device=WAN Miniport (SSTP)",
                "PhoneNumber=" + server, "AreaCode=", "CountryCode=0", "CountryID=0", "UseDialingRules=0",
                "Comment=", "FriendlyName=", "LastSelectedPhone=0", "PromoteAlternates=0", "TryNextAlternateOnFail=1",
                "IpPrioritizeRemote=1", "IpInterfaceMetric=0", "IpHeaderCompression=0",
                "IpAddress=0.0.0.0", "IpDnsAddress=0.0.0.0", "IpDns2Address=0.0.0.0", "IpWinsAddress=0.0.0.0", "IpWins2Address=0.0.0.0",
                "IpAssign=1", "IpNameAssign=1", "IpDnsFlags=0", "IpNBTFlags=1", "TcpWindowSize=0", "UseFlags=2", "IpSecFlags=0",
                "IpDnsSuffix=", "Ipv6Assign=1", "Ipv6PrioritizeRemote=1", "Ipv6InterfaceMetric=0", "Ipv6NameAssign=1",
                "DisableClassBasedDefaultRoute=0", "NetworkOutageTime=0",
                "NETCOMPONENTS=", "ms_msclient=1", "ms_server=1",
                "",
            };
            File.WriteAllText(path, existing.TrimEnd() + "\r\n\r\n" + string.Join("\r\n", section), Encoding.Default);
        }

        /// <summary>Creates (or replaces) the "VPNSTAR" PPTP connection (TCP 1723 + GRE). Windows 7 .. 11.</summary>
        public static void CreateProfilePptp(string serverAddress)
        {
            Hangup();
            if (HasCmdlet())
            {
                string name = PsQuote(ProfileName);
                string settings = " -ServerAddress " + PsQuote(serverAddress) +
                                  " -TunnelType Pptp -AuthenticationMethod MSChapv2 -EncryptionLevel Optional -Force";
                string cmd = "$ErrorActionPreference='SilentlyContinue'; Remove-VpnConnection -Name " + name + " -Force; " +
                             "$ErrorActionPreference='Stop'; Add-VpnConnection -Name " + name + settings;
                string o;
                int rc = PowerShell(cmd, out o);
                if (rc != 0 && o.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0)
                    rc = PowerShell("Set-VpnConnection -Name " + name + settings, out o);
                if (rc != 0) throw new IOException("Could not create the VPN connection: " + FirstLine(o));
            }
            else
            {
                WritePhonebookPptp(serverAddress);
            }
        }

        // Windows 7 / 8 without the PowerShell VPN cmdlets: PPTP phonebook entry (VpnStrategy 1 = PPTP only).
        private static void WritePhonebookPptp(string server)
        {
            string path = PhonebookPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string existing = File.Exists(path) ? File.ReadAllText(path, Encoding.Default) : "";
            existing = new Regex(@"^\[" + ProfileName + @"\][\s\S]*?(?=^\[|\z)", RegexOptions.Multiline).Replace(existing, "");
            string[] section = new string[]
            {
                "[" + ProfileName + "]",
                "Encoding=1", "PBVersion=3", "Type=2", "AutoLogon=0", "UseRasCredentials=1",
                "VpnStrategy=1", "ExcludedProtocols=8", "LcpExtensions=1", "DataEncryption=8", "SwCompress=0",
                "NegotiateMultilinkAlways=0", "SkipNwcWarning=0", "SkipDownLevelDialog=0", "SkipDoubleDialDialog=0",
                "DialMode=1", "OverridePref=15", "RedialAttempts=0", "RedialSeconds=60", "IdleDisconnectSeconds=0",
                "RedialOnLinkFailure=0", "CallbackMode=0", "AuthenticateServer=0", "ShareMsFilePrint=0",
                "BindMsNetClient=0", "SharedPhoneNumbers=0", "GlobalDeviceSettings=0",
                "MEDIA=rastapi", "DEVICE=vpn", "Device=WAN Miniport (PPTP)",
                "PhoneNumber=" + server, "AreaCode=", "CountryCode=0", "CountryID=0", "UseDialingRules=0",
                "Comment=", "FriendlyName=", "LastSelectedPhone=0", "PromoteAlternates=0", "TryNextAlternateOnFail=1",
                "IpPrioritizeRemote=1", "IpInterfaceMetric=0", "IpHeaderCompression=0",
                "IpAddress=0.0.0.0", "IpDnsAddress=0.0.0.0", "IpDns2Address=0.0.0.0", "IpWinsAddress=0.0.0.0", "IpWins2Address=0.0.0.0",
                "IpAssign=1", "IpNameAssign=1", "IpDnsFlags=0", "IpNBTFlags=1", "TcpWindowSize=0", "UseFlags=2", "IpSecFlags=0",
                "IpDnsSuffix=", "Ipv6Assign=1", "Ipv6PrioritizeRemote=1", "Ipv6InterfaceMetric=0", "Ipv6NameAssign=1",
                "DisableClassBasedDefaultRoute=0", "NetworkOutageTime=0",
                "NETCOMPONENTS=", "ms_msclient=1", "ms_server=1",
                "",
            };
            File.WriteAllText(path, existing.TrimEnd() + "\r\n\r\n" + string.Join("\r\n", section), Encoding.Default);
        }

        public static void RemoveProfile()
        {
            try
            {
                string o;
                if (HasCmdlet()) PowerShell("Remove-VpnConnection -Name " + PsQuote(ProfileName) + " -Force", out o);
            }
            catch (Exception) { }
        }

        // Windows 7 / 8: no PowerShell VPN cmdlets, so write the phonebook entry ourselves.
        private static string PhonebookPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                @"Microsoft\Network\Connections\Pbk\rasphone.pbk");
        }

        private static void WritePhonebook(string server)
        {
            string path = PhonebookPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string existing = File.Exists(path) ? File.ReadAllText(path, Encoding.Default) : "";
            existing = new Regex(@"^\[" + ProfileName + @"\][\s\S]*?(?=^\[|\z)", RegexOptions.Multiline).Replace(existing, "");
            string[] section = new string[]
            {
                "[" + ProfileName + "]",
                "Encoding=1", "PBVersion=3", "Type=2", "AutoLogon=0", "UseRasCredentials=1",
                "VpnStrategy=3", "ExcludedProtocols=8", "LcpExtensions=1", "DataEncryption=8", "SwCompress=0",
                "NegotiateMultilinkAlways=0", "SkipNwcWarning=0", "SkipDownLevelDialog=0", "SkipDoubleDialDialog=0",
                "DialMode=1", "OverridePref=15", "RedialAttempts=0", "RedialSeconds=60", "IdleDisconnectSeconds=0",
                "RedialOnLinkFailure=0", "CallbackMode=0", "AuthenticateServer=0", "ShareMsFilePrint=0",
                "BindMsNetClient=0", "SharedPhoneNumbers=0", "GlobalDeviceSettings=0",
                "MEDIA=rastapi", "DEVICE=vpn", "Device=WAN Miniport (L2TP)",
                "PhoneNumber=" + server, "AreaCode=", "CountryCode=0", "CountryID=0", "UseDialingRules=0",
                "Comment=", "FriendlyName=", "LastSelectedPhone=0", "PromoteAlternates=0", "TryNextAlternateOnFail=1",
                "IpPrioritizeRemote=1", "IpInterfaceMetric=0", "IpHeaderCompression=0",
                "IpAddress=0.0.0.0", "IpDnsAddress=0.0.0.0", "IpDns2Address=0.0.0.0", "IpWinsAddress=0.0.0.0", "IpWins2Address=0.0.0.0",
                "IpAssign=1", "IpNameAssign=1", "IpDnsFlags=0", "IpNBTFlags=1", "TcpWindowSize=0", "UseFlags=2", "IpSecFlags=0",
                "IpDnsSuffix=", "Ipv6Assign=1", "Ipv6PrioritizeRemote=1", "Ipv6InterfaceMetric=0", "Ipv6NameAssign=1",
                "DisableClassBasedDefaultRoute=0", "NetworkOutageTime=0",
                "NETCOMPONENTS=", "ms_msclient=1", "ms_server=1",
                "",
            };
            File.WriteAllText(path, existing.TrimEnd() + "\r\n\r\n" + string.Join("\r\n", section), Encoding.Default);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct RASCREDENTIALS
        {
            public int dwSize;
            public int dwMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)] public string szUserName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)] public string szPassword;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)] public string szDomain;
        }

        [DllImport("rasapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RasSetCredentials(string lpszPhonebook, string lpszEntry, ref RASCREDENTIALS lpCredentials, bool fClearCredentials);

        private const int RASCM_PreSharedKey = 0x10;

        private static void SetPresharedKey(string psk)
        {
            RASCREDENTIALS c = new RASCREDENTIALS();
            c.dwSize = Marshal.SizeOf(typeof(RASCREDENTIALS));
            c.dwMask = RASCM_PreSharedKey;
            c.szUserName = "";
            c.szPassword = psk;
            c.szDomain = "";
            int rc = RasSetCredentials(PhonebookPath(), ProfileName, ref c, false);
            if (rc != 0) throw new IOException("Could not store the IPsec secret (RAS error " + rc + ")");
        }

        // ------------------------------------------------------------------ dial / hang up

        /// <summary>Dials the connection. Returns 0 on success, otherwise the Windows RAS error number.</summary>
        public static int Dial(string user, string pass, out string output)
        {
            string args = Quote(ProfileName) + " " + Quote(user) + " " + Quote(pass);
            return Run("rasdial.exe", args, 120000, out output, true);
        }

        public static void CancelDial()
        {
            lock (DialGate)
            {
                try { if (dialProcess != null && !dialProcess.HasExited) dialProcess.Kill(); } catch (Exception) { }
            }
        }

        public static void Hangup()
        {
            try
            {
                string o;
                Run("rasdial.exe", Quote(ProfileName) + " /disconnect", 20000, out o, false);
            }
            catch (Exception) { }
        }

        public static bool IsUp()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                    if (ni.Name == ProfileName && ni.OperationalStatus == OperationalStatus.Up) return true;
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>Optional MTU and DNS settings for the VPN adapter (best effort).</summary>
        public static void ApplyNetwork(int mtu, string dns1, string dns2)
        {
            string o;
            try
            {
                int rc = Run("netsh.exe", "interface ipv4 set subinterface name=" + Quote(ProfileName) + " mtu=" + mtu + " store=active", 15000, out o);
                if (rc != 0) Log.D("MTU not applied: " + o.Trim());
                if (!string.IsNullOrWhiteSpace(dns1))
                {
                    rc = Run("netsh.exe", "interface ipv4 set dnsservers name=" + Quote(ProfileName) + " source=static address=" + dns1.Trim() + " validate=no", 15000, out o);
                    if (rc != 0) Log.D("DNS not applied: " + o.Trim());
                    if (!string.IsNullOrWhiteSpace(dns2))
                        Run("netsh.exe", "interface ipv4 add dnsservers name=" + Quote(ProfileName) + " address=" + dns2.Trim() + " index=2 validate=no", 15000, out o);
                }
            }
            catch (Exception e) { Log.D("Network settings not applied: " + e.Message); }
        }

        public static string Explain(int code, string output)
        {
            string text;
            switch (code)
            {
                case -1: text = "timed out"; break;
                case 691: text = "authentication failed (wrong username or password)"; break;
                case 789: text = "IPsec negotiation failed (check the IPsec secret)"; break;
                case 809: text = "no answer from the server (UDP 500/4500 blocked by firewall or router?)"; break;
                case 800: text = "the VPN connection could not be established"; break;
                case 868: text = "the server name could not be resolved"; break;
                case 721: text = "the remote computer did not respond"; break;
                case 619: text = "the port was disconnected"; break;
                case 651: text = "the modem or VPN device reported an error"; break;
                case -2146762487: text = "the server's SSL certificate is not trusted by Windows (self-signed, or issued by an unknown authority)"; break;
                case -2146762486: text = "Windows could not build a trusted certificate chain (the server must also send the intermediate certificate)"; break;
                case -2146762481: text = "the server's SSL certificate was issued for a different name"; break;
                case -2146762495: text = "the server's SSL certificate has expired"; break;
                case -2146885613: case -2146885614: text = "Windows could not check whether the server's certificate was revoked"; break;
                default: text = "Windows RAS error " + code; break;
            }
            string o = (output ?? "").Trim().Replace("\r", " ").Replace("\n", " ");
            return o.Length > 0 && o.Length < 200 ? text + " [" + o + "]" : text;
        }
    }
}
