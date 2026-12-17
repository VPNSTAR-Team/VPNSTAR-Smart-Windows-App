using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace VpnStar
{
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static readonly List<string> Lines = new List<string>();
        public static event Action Changed;

        private static readonly Regex IpRegex = new Regex(@"\b(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})\b");
        private static string[] domains = new string[] { "vipshopstar.com", "vpshopstar.com" };

        /// <summary>Domains to hide (main and backup domain from the settings, and the domain part of a custom server).</summary>
        public static void SetDomains(params string[] names)
        {
            List<string> list = new List<string>();
            list.Add("vipshopstar.com");
            list.Add("vpshopstar.com");
            foreach (string n in names)
            {
                string d = (n ?? "").Trim().ToLowerInvariant();
                if (d.Contains(".") && !list.Contains(d)) list.Add(d);
                int i = d.IndexOf('.');
                if (i > 0)
                {
                    string rest = d.Substring(i + 1);
                    if (rest.Contains(".") && !list.Contains(rest)) list.Add(rest);   // "vpn.example.com" -> hide "example.com"
                }
            }
            lock (Gate) { domains = list.ToArray(); }
        }

        /// <summary>smart.vipshopstar.com -> smart.********   and   178.83.46.58 -> ***.***.46.58</summary>
        public static string Mask(string message)
        {
            string[] ds;
            lock (Gate) { ds = domains; }
            string o = message ?? "";
            foreach (string d in ds)
            {
                string e = Regex.Escape(d);
                o = Regex.Replace(o, @"\b([A-Za-z0-9-]+)\." + e, "$1.********", RegexOptions.IgnoreCase);
                o = Regex.Replace(o, @"\b" + e, "********", RegexOptions.IgnoreCase);
            }
            return IpRegex.Replace(o, "***.***.$3.$4");
        }

        public static void D(string message)
        {
            lock (Gate)
            {
                Lines.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + Mask(message));
                if (Lines.Count > 400) Lines.RemoveRange(0, Lines.Count - 400);
            }
            Action h = Changed;
            if (h != null) h();
        }

        public static void Clear()
        {
            lock (Gate) { Lines.Clear(); }
            Action h = Changed;
            if (h != null) h();
        }

        public static string All()
        {
            lock (Gate)
            {
                StringBuilder sb = new StringBuilder();
                foreach (string l in Lines) sb.AppendLine(l);
                return sb.ToString();
            }
        }

        public static string Last()
        {
            lock (Gate) { return Lines.Count == 0 ? "" : Lines[Lines.Count - 1]; }
        }
    }
}
