using System;
using System.Collections.Generic;

namespace VpnStar
{
    internal sealed class Country
    {
        public string Code, Fa, En;
        public Country(string code, string fa, string en) { Code = code; Fa = fa; En = en; }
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
        public static bool Ready(this Proto p) { return p == Proto.Smart || p == Proto.L2TP || p == Proto.SSTP; }
        public static bool Emergency(this Proto p) { return p == Proto.PPTP; }
    }

    /// <summary>
    /// Server naming: sub-domain = two letters of the country + "s";
    /// default domain sub.vipshopstar.com, backup domain sub.vpshopstar.com.
    /// </summary>
    internal static class Countries
    {
        public const string Smart = "smart";

        public static readonly List<Country> List = new List<Country>
        {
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
            if (code == "uk") return "GB";
            if (code == "fn") return "FI";
            return code.ToUpperInvariant();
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
            string sub = s.Country == Smart ? "smart" : s.Country + "s";
            return new string[] { sub + "." + s.Domain1, sub + "." + s.Domain2 };
        }
    }
}
