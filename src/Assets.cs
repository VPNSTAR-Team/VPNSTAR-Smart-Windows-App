using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VpnStar
{
    internal static class Assets
    {
        private static Stream Open(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        public static ImageSource Logo()
        {
            try
            {
                using (Stream s = Open("logo.png"))
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = s;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch (Exception) { return null; }
        }

        private static readonly System.Collections.Generic.Dictionary<string, ImageSource> FlagCache =
            new System.Collections.Generic.Dictionary<string, ImageSource>();

        /// <summary>Small flag image for a two-letter ISO country code, or null if we have none.</summary>
        public static ImageSource Flag(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return null;
            string key = iso.ToLowerInvariant();
            lock (FlagCache)
            {
                ImageSource cached;
                if (FlagCache.TryGetValue(key, out cached)) return cached;
                ImageSource result = null;
                try
                {
                    using (Stream s = Open("flag_" + key + ".png"))
                    {
                        if (s != null)
                        {
                            BitmapImage bi = new BitmapImage();
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.StreamSource = s;
                            bi.EndInit();
                            bi.Freeze();
                            result = bi;
                        }
                    }
                }
                catch (Exception) { result = null; }
                FlagCache[key] = result;
                return result;
            }
        }

        public static ImageSource WindowIcon()
        {
            try
            {
                using (Stream s = Open("app.ico"))
                {
                    BitmapFrame f = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    f.Freeze();
                    return f;
                }
            }
            catch (Exception) { return null; }
        }

        public static System.Drawing.Icon TrayIcon()
        {
            try
            {
                using (Stream s = Open("app.ico")) { return new System.Drawing.Icon(s); }
            }
            catch (Exception) { return System.Drawing.SystemIcons.Application; }
        }
    }
}
