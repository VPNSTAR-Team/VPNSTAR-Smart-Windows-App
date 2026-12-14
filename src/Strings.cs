using System.Collections.Generic;

namespace VpnStar
{
    /// <summary>All texts, Persian and English (same wording as the Android app).</summary>
    internal static class Str
    {
        public static string Lang = "fa";

        public static string Get(string key)
        {
            Dictionary<string, string> d = Lang == "fa" ? Fa : En;
            string v;
            return d.TryGetValue(key, out v) ? v : key;
        }

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "username", "Username" },
            { "password", "Password" },
            { "protocol", "Protocol" },
            { "recommended", "Recommended" },
            { "emergency", "Emergency only (weak security)" },
            { "connect", "Connect" },
            { "disconnect", "Disconnect" },
            { "settings", "Settings" },
            { "back", "Back" },
            { "server", "Custom server (optional, overrides country)" },
            { "mtu", "MTU" },
            { "dns1", "DNS 1" },
            { "dns2", "DNS 2" },
            { "psk", "IPsec secret" },
            { "auto_reconnect", "Auto reconnect" },
            { "default_protocol", "Default protocol" },
            { "language", "Language" },
            { "st_idle", "Disconnected" },
            { "st_connecting", "Connecting..." },
            { "st_connected", "Connected" },
            { "st_error", "Error" },
            { "log", "Log" },
            { "copy", "Copy" },
            { "coming_soon", "Coming soon" },
            { "country", "Country" },
            { "smart_server", "Smart server (recommended)" },
            { "domain1", "Main domain" },
            { "domain2", "Backup domain" },
            { "kill_switch", "Kill switch" },
            { "kill_switch_hint", "Blocks internet traffic outside the VPN while it is connecting, reconnecting or after a sudden drop (uses Windows Firewall). It is released when you disconnect, exit the app or when reconnecting gives up." },
            { "remember_login", "Remember username and password" },
            { "get_account", "Buy an account" },
            { "country_protocol", "Country & protocol" },
            { "sstp_port", "SSTP port" },
            { "check_seconds", "Connection loss detection (seconds)" },
            { "smart_protocol", "Smart" },
            { "smart_hint", "L2TP first, then SSTP automatically" },
            { "account_expired", "Your service time has expired. Please buy a new account." },
            { "website", "Website" },
            { "telegram_bot", "Telegram bot & mini app" },
            { "tray_running", "VPN STAR is still running in the system tray." },
            { "tray_show", "Show" },
            { "tray_exit", "Disconnect and exit" },
            { "already_running", "VPN STAR is already running (look in the system tray)." },
        };

        private static readonly Dictionary<string, string> Fa = new Dictionary<string, string>
        {
            { "username", "نام کاربری" },
            { "password", "رمز عبور" },
            { "protocol", "پروتکل" },
            { "recommended", "پیشنهادی" },
            { "emergency", "فقط برای مواقع ضروری (امنیت پایین)" },
            { "connect", "اتصال" },
            { "disconnect", "قطع اتصال" },
            { "settings", "تنظیمات" },
            { "back", "بازگشت" },
            { "server", "سرور دلخواه (اختیاری، جایگزین کشور)" },
            { "mtu", "MTU" },
            { "dns1", "DNS اول" },
            { "dns2", "DNS دوم" },
            { "psk", "کلید IPsec" },
            { "auto_reconnect", "اتصال مجدد خودکار" },
            { "default_protocol", "پروتکل پیش‌فرض" },
            { "language", "زبان" },
            { "st_idle", "قطع" },
            { "st_connecting", "در حال اتصال…" },
            { "st_connected", "متصل" },
            { "st_error", "خطا" },
            { "log", "گزارش" },
            { "copy", "کپی" },
            { "coming_soon", "به‌زودی" },
            { "country", "کشور" },
            { "smart_server", "سرور هوشمند (پیشنهادی)" },
            { "domain1", "دامنه اصلی" },
            { "domain2", "دامنه پشتیبان" },
            { "kill_switch", "قطع‌کننده‌ی اضطراری (Kill Switch)" },
            { "kill_switch_hint", "هنگام اتصال، اتصال مجدد یا قطع ناگهانی VPN، ترافیک اینترنت خارج از VPN را با فایروال ویندوز مسدود می‌کند. با قطع اتصال توسط شما، خروج از برنامه یا پایان تلاش‌های اتصال مجدد، مسدودسازی برداشته می‌شود." },
            { "remember_login", "ذخیره نام کاربری و رمز عبور" },
            { "get_account", "خرید اکانت" },
            { "country_protocol", "کشور و پروتکل" },
            { "sstp_port", "پورت SSTP" },
            { "check_seconds", "زمان تشخیص قطع اتصال (ثانیه)" },
            { "smart_protocol", "هوشمند" },
            { "smart_hint", "ابتدا L2TP، در صورت نیاز خودکار SSTP" },
            { "account_expired", "زمان استفاده سرویس شما به پایان رسیده است لطفا اکانت جدید خریداری کنید" },
            { "website", "وب‌سایت" },
            { "telegram_bot", "ربات و مینی‌اپ تلگرام" },
            { "tray_running", "VPN STAR هنوز در نوار وظیفه (کنار ساعت) در حال اجراست." },
            { "tray_show", "نمایش" },
            { "tray_exit", "قطع اتصال و خروج" },
            { "already_running", "VPN STAR از قبل در حال اجراست (کنار ساعت را ببینید)." },
        };
    }
}
