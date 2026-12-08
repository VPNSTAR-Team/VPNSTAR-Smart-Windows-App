using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace VpnStar
{
    /// <summary>
    /// Windows Firewall rules that block Internet traffic on the physical adapters (Ethernet / Wi-Fi),
    /// except to the VPN server and the local network. Traffic inside the VPN adapter is not affected.
    /// </summary>
    internal static class KillSwitch
    {
        private const string RuleName = "VPNSTAR-KS";

        private static uint ToU(IPAddress a)
        {
            byte[] b = a.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        private static string Ip(ulong v)
        {
            return ((v >> 24) & 255) + "." + ((v >> 16) & 255) + "." + ((v >> 8) & 255) + "." + (v & 255);
        }

        public static void Apply(IPAddress[] serverIps)
        {
            Remove();
            List<ulong[]> allow = new List<ulong[]>();
            allow.Add(new ulong[] { 0x7F000000UL, 0x7FFFFFFFUL });   // loopback
            allow.Add(new ulong[] { 0x0A000000UL, 0x0AFFFFFFUL });   // 10.0.0.0/8
            allow.Add(new ulong[] { 0xAC100000UL, 0xAC1FFFFFUL });   // 172.16.0.0/12
            allow.Add(new ulong[] { 0xC0A80000UL, 0xC0A8FFFFUL });   // 192.168.0.0/16
            allow.Add(new ulong[] { 0xA9FE0000UL, 0xA9FEFFFFUL });   // link-local
            allow.Add(new ulong[] { 0x64400000UL, 0x647FFFFFUL });   // 100.64.0.0/10
            allow.Add(new ulong[] { 0xE0000000UL, 0xFFFFFFFFUL });   // multicast + broadcast
            foreach (IPAddress ip in serverIps)
            {
                ulong u = ToU(ip);
                allow.Add(new ulong[] { u, u });
            }
            allow.Sort(delegate (ulong[] a, ulong[] b) { return a[0].CompareTo(b[0]); });

            List<string> blocked = new List<string>();
            ulong cursor = 0;
            foreach (ulong[] r in allow)
            {
                if (r[0] > cursor) blocked.Add(Ip(cursor) + "-" + Ip(r[0] - 1));
                if (r[1] + 1 > cursor) cursor = r[1] + 1;
            }
            if (cursor <= 0xFFFFFFFFUL) blocked.Add(Ip(cursor) + "-" + Ip(0xFFFFFFFFUL));
            string v4 = string.Join(",", blocked.ToArray());

            string[] kinds = new string[] { "lan", "wireless" };
            foreach (string kind in kinds)
            {
                Add(kind, v4);
                Add(kind, "2000::/3");     // block IPv6 Internet as well
            }
            Log.D("Kill switch active");
        }

        private static void Add(string interfaceType, string remoteIp)
        {
            string o;
            int rc = Vpn.Run("netsh.exe",
                "advfirewall firewall add rule name=\"" + RuleName + "\" dir=out action=block profile=any enable=yes interfacetype=" +
                interfaceType + " remoteip=" + remoteIp, 20000, out o);
            if (rc != 0) Log.D("Kill switch rule failed: " + o.Trim());
        }

        public static void Remove()
        {
            try
            {
                string o;
                Vpn.Run("netsh.exe", "advfirewall firewall delete rule name=\"" + RuleName + "\"", 20000, out o);
            }
            catch (Exception) { }
        }
    }
}
