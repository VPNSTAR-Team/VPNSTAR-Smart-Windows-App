using System;
using System.Collections.Generic;

namespace VpnStar
{
    internal sealed class Country
    {
        public string Code, Fa, En, Sub;
        public Country(string code, string fa, string en) { Code = code; Fa = fa; En = en; Sub = code + "s"; }
        public Country(string code, string fa, string en, string sub) { Code = code; Fa = fa; En = en; Sub = sub; }
    }

    internal enum Proto { Smart, L2TP, SSTP, PPTP }

    internal static class ProtoExt
    {
        public static string Label(this Proto p)
        {
            switch (p)
            {
                case Proto.Smart: return "Smart";
                case Proto.L2TP: return "L2TP/IPsec";
                case Proto.SSTP: return "SSTP";
                default: return "PPTP";
            }
        }
        /// <summary>Name shown in the UI (the Smart protocol is translated).</summary>
        public static string DisplayName(this Proto p) { return p == Proto.Smart ? Str.Get("smart_protocol") : p.Label(); }
        public static bool Ready(this Proto p) { return true; }
        public static bool Emergency(this Proto p) { return p == Proto.PPTP; }
    }

    /// <summary>
    /// Server naming: sub-domain = two letters of the country + "s";
    /// default domain sub.vipshopstar.com, backup domain sub.vpshopstar.com.
    /// </summary>
    internal static class Countries
    {
        public const string Smart = "smart";

        /// <summary>Special servers: their sub-domain is not "&lt;code&gt;s"; they have no country flag of their own.</summary>
        private static bool IsSpecial(string code) { return code == "free" || code == "ytb" || code == "ais"; }

        public static readonly List<Country> List = new List<Country>
        {
            new Country("free", "رایگان", "Free", "free"),
            new Country("ytb", "YouTube (بدون تبلیغات)", "YouTube (ad-free)", "ytb"),
            new Country("ais", "هوش مصنوعی Ai", "AI (artificial intelligence)", "ais"),
            new Country("de", "آلمان", "Germany"),
            new Country("fr", "فرانسه", "France"),
            new Country("uk", "انگلیس", "United Kingdom"),
            new Country("nl", "هلند", "Netherlands"),
            new Country("fn", "فنلاند", "Finland"),
            new Country("pl", "لهستان", "Poland"),
            new Country("us", "آمریکا", "United States"),
            new Country("ca", "کانادا", "Canada"),
            new Country("tr", "ترکیه", "Turkey"),
            new Country("ae", "امارات", "UAE"),
            new Country("se", "سوئد", "Sweden"),
            new Country("ch", "سوئیس", "Switzerland"),
            new Country("it", "ایتالیا", "Italy"),
            new Country("es", "اسپانیا", "Spain"),
            new Country("at", "اتریش", "Austria"),
            new Country("be", "بلژیک", "Belgium"),
            new Country("cz", "چک", "Czechia"),
            new Country("ro", "رومانی", "Romania"),
            new Country("no", "نروژ", "Norway"),
            new Country("dk", "دانمارک", "Denmark"),
            new Country("ie", "ایرلند", "Ireland"),
            new Country("ru", "روسیه", "Russia"),
            new Country("ua", "اوکراین", "Ukraine"),
            new Country("jp", "ژاپن", "Japan"),
            new Country("sg", "سنگاپور", "Singapore"),
            new Country("in", "هند", "India"),
            new Country("au", "استرالیا", "Australia"),
        };

        /// <summary>ISO 3166 code used for the flag (our sub-domain codes differ for UK and Finland).</summary>
        public static string IsoOf(string code)
        {
            if (IsSpecial(code)) return "";          // unknown exit country: it is looked up after connecting
            if (code == "uk") return "GB";
            if (code == "fn") return "FI";
            return code.ToUpperInvariant();
        }

        /// <summary>Sub-domain of a server entry ("&lt;code&gt;s" for the countries).</summary>
        public static string SubOf(string code)
        {
            foreach (Country c in List) if (c.Code == code) return c.Sub;
            return code + "s";
        }

        public static string NameOf(string code)
        {
            if (code == Smart) return Str.Get("smart_server");
            foreach (Country c in List)
                if (c.Code == code) return Str.Lang == "fa" ? c.Fa : c.En;
            return code;
        }

        /// <summary>Hosts to try, in order: default domain first, then the backup domain.</summary>
        public static string[] Hosts(AppSettings s)
        {
            if (!string.IsNullOrWhiteSpace(s.Server)) return new string[] { s.Server.Trim() };
            string sub = s.Country == Smart ? "smart" : SubOf(s.Country);
            return new string[] { sub + "." + s.Domain1, sub + "." + s.Domain2 };
        }
    }
}
