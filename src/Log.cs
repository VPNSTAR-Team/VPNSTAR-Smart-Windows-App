using System;
using System.Collections.Generic;
using System.Text;

namespace VpnStar
{
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static readonly List<string> Lines = new List<string>();
        public static event Action Changed;

        public static void D(string message)
        {
            lock (Gate)
            {
                Lines.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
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
