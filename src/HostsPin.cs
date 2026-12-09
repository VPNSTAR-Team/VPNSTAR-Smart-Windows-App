using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace VpnStar
{
    /// <summary>
    /// SSTP + kill switch only: pins the server name to the IP address that the firewall rules allow, so that
    /// Windows connects to exactly that address (the name is needed for the certificate check). Entries carry a tag
    /// and are removed again when the connection stops and at every start of the app.
    /// </summary>
    internal static class HostsPin
    {
        private const string Tag = "# VPNSTAR";

        private static string HostsFile
        {
            get { return Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts"); }
        }

        private static void FlushDns()
        {
            try
            {
                string o;
                Vpn.Run("ipconfig.exe", "/flushdns", 10000, out o);
            }
            catch (Exception) { }
        }

        public static void Pin(string host, IPAddress ip)
        {
            try
            {
                Unpin();
                List<string> lines = new List<string>();
                if (File.Exists(HostsFile)) lines.AddRange(File.ReadAllLines(HostsFile));
                lines.Add(ip + " " + host + " " + Tag);
                File.WriteAllLines(HostsFile, lines.ToArray(), new UTF8Encoding(false));
                FlushDns();
                Log.D("Server name pinned to " + ip);
            }
            catch (Exception e)
            {
                Log.D("Could not pin the server name (" + e.Message + ")");
            }
        }

        public static void Unpin()
        {
            try
            {
                if (!File.Exists(HostsFile)) return;
                string[] lines = File.ReadAllLines(HostsFile);
                List<string> keep = new List<string>();
                bool any = false;
                foreach (string l in lines)
                {
                    if (l.TrimEnd().EndsWith(Tag, StringComparison.Ordinal)) { any = true; continue; }
                    keep.Add(l);
                }
                if (!any) return;
                File.WriteAllLines(HostsFile, keep.ToArray(), new UTF8Encoding(false));
                FlushDns();
            }
            catch (Exception) { }
        }
    }
}
