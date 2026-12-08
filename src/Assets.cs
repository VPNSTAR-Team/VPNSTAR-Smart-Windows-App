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
