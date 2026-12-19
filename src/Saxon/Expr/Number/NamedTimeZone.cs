// Ported from net/sf/saxon/expr/number/NamedTimeZone.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections.Concurrent;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Expr.Number;

/// <summary>
/// Names of civil timezones, for the date formatting functions: the timezones of each country,
/// short names such as "EST", and whether a moment is in summer time.
/// </summary>
/// <remarks>
/// The Java uses <c>java.time.ZoneId</c>, with the JVM's own timezone database; the port uses
/// <see cref="TimeZoneInfo"/>, with the platform's (on .NET Framework, through the Windows names
/// of the IANA names in <c>WindowsTimeZones</c>). A moment outside the years 1 to 9999 is taken
/// as the nearest moment inside them.
/// </remarks>
internal static class NamedTimeZone
{
    private static readonly Dictionary<string, List<string>> IdForCountry = new(StringComparer.Ordinal);
    private static readonly List<string> WorldTimeZones = [];
    private static readonly ConcurrentDictionary<string, TimeZoneInfo?> Zones = new(StringComparer.Ordinal);

    private static void Tz(string country, string zoneId, bool major = false)
    {
        if (!IdForCountry.TryGetValue(country, out var list))
        {
            list = new List<string>(4);
            IdForCountry[country] = list;
        }
        list.Add(zoneId);
        if (major)
        {
            WorldTimeZones.Add(zoneId);
        }
    }

#pragma warning disable CA1810 // The table is built as in the Java, one call per timezone.
    static NamedTimeZone()
    {
        Tz("us", "America/New_York", true);
        Tz("us", "America/Chicago", true);
        Tz("us", "America/Denver", true);
        Tz("us", "America/Los_Angeles", true);
        Tz("us", "America/Anchorage", true);
        Tz("us", "America/Halifax", true);
        Tz("us", "Pacific/Honolulu", true);
        Tz("ca", "Canada/Pacific");
        Tz("ca", "Canada/Mountain");
        Tz("ca", "Canada/Central");
        Tz("ca", "Canada/Eastern");
        Tz("ca", "Canada/Atlantic");
        Tz("au", "Australia/Sydney", true);
        Tz("au", "Australia/Darwin", true);
        Tz("au", "Australia/Perth", true);
        Tz("ru", "Europe/Moscow", true);
        Tz("ru", "Europe/Samara");
        Tz("ru", "Asia/Yekaterinburg");
        Tz("ru", "Asia/Novosibirsk");
        Tz("ru", "Asia/Krasnoyarsk");
        Tz("ru", "Asia/Irkutsk");
        Tz("ru", "Asia/Chita");
        Tz("ru", "Asia/Vladivostok");
        Tz("an", "Europe/Andorra");
        Tz("ae", "Asia/Abu_Dhabi");
        Tz("af", "Asia/Kabul");
        Tz("al", "Europe/Tirana");
        Tz("am", "Asia/Yerevan");
        Tz("ao", "Africa/Luanda");
        Tz("ar", "America/Buenos_Aires");
        Tz("as", "Pacific/Samoa");
        Tz("at", "Europe/Vienna");
        Tz("aw", "America/Aruba");
        Tz("az", "Asia/Baku");
        Tz("ba", "Europe/Sarajevo");
        Tz("bb", "America/Barbados");
        Tz("bd", "Asia/Dhaka");
        Tz("be", "Europe/Brussels", true);
        Tz("bf", "Africa/Ouagadougou");
        Tz("bg", "Europe/Sofia");
        Tz("bh", "Asia/Bahrain");
        Tz("bi", "Africa/Bujumbura");
        Tz("bm", "Atlantic/Bermuda");
        Tz("bn", "Asia/Brunei");
        Tz("bo", "America/La_Paz");
        Tz("br", "America/Sao_Paulo");
        Tz("bs", "America/Nassau");
        Tz("bw", "Gaborone");
        Tz("by", "Europe/Minsk");
        Tz("bz", "America/Belize");
        Tz("cd", "Africa/Kinshasa");
        Tz("ch", "Europe/Zurich");
        Tz("ci", "Africa/Abidjan");
        Tz("cl", "America/Santiago");
        Tz("cn", "Asia/Shanghai");
        Tz("co", "America/Bogota");
        Tz("cr", "America/Costa_Rica");
        Tz("cu", "America/Cuba");
        Tz("cv", "Atlantic/Cape_Verde");
        Tz("cy", "Asia/Nicosia");
        Tz("cz", "Europe/Prague");
        Tz("de", "Europe/Berlin");
        Tz("dj", "Africa/Djibouti");
        Tz("dk", "Europe/Copenhagen");
        Tz("do", "America/Santo_Domingo");
        Tz("dz", "Africa/Algiers");
        Tz("ec", "America/Quito");
        Tz("ee", "Europe/Tallinn");
        Tz("eg", "Africa/Cairo");
        Tz("er", "Africa/Asmara");
        Tz("es", "Europe/Madrid");
        Tz("fi", "Europe/Helsinki");
        Tz("fj", "Pacific/Fiji");
        Tz("fk", "America/Stanley");
        Tz("fr", "Europe/Paris");
        Tz("ga", "Africa/Libreville");
        Tz("gb", "Europe/London");
        Tz("gd", "America/Grenada");
        Tz("ge", "Asia/Tbilisi");
        Tz("gh", "Africa/Accra");
        Tz("gm", "Africa/Banjul");
        Tz("gn", "Africa/Conakry");
        Tz("gr", "Europe/Athens");
        Tz("gy", "America/Guyana");
        Tz("hk", "Asia/Hong_Kong");
        Tz("hn", "America/Tegucigalpa");
        Tz("hr", "Europe/Zagreb");
        Tz("ht", "America/Port-au-Prince");
        Tz("hu", "Europe/Budapest");
        Tz("id", "Asia/Jakarta");
        Tz("ie", "Europe/Dublin");
        Tz("il", "Asia/Tel_Aviv", true);
        Tz("in", "Asia/Calcutta", true);
        Tz("iq", "Asia/Baghdad");
        Tz("ir", "Asia/Tehran");
        Tz("is", "Atlantic/Reykjavik");
        Tz("it", "Europe/Rome");
        Tz("jm", "America/Jamaica");
        Tz("jo", "Asia/Amman");
        Tz("jp", "Asia/Tokyo", true);
        Tz("ke", "Africa/Nairobi");
        Tz("kg", "Asia/Bishkek");
        Tz("kh", "Asia/Phnom_Penh");
        Tz("kp", "Asia/Pyongyang");
        Tz("kr", "Asia/Seoul");
        Tz("kw", "Asia/Kuwait");
        Tz("lb", "Asia/Beirut");
        Tz("li", "Europe/Liechtenstein");
        Tz("lk", "Asia/Colombo");
        Tz("lr", "Africa/Monrovia");
        Tz("ls", "Africa/Maseru");
        Tz("lt", "Europe/Vilnius");
        Tz("lu", "Europe/Luxembourg");
        Tz("lv", "Europe/Riga");
        Tz("ly", "Africa/Tripoli");
        Tz("ma", "Africa/Rabat");
        Tz("mc", "Europe/Monaco");
        Tz("md", "Europe/Chisinau");
        Tz("mg", "Indian/Antananarivo");
        Tz("mk", "Europe/Skopje");
        Tz("ml", "Africa/Bamako");
        Tz("mm", "Asia/Rangoon");
        Tz("mn", "Asia/Ulaanbaatar");
        Tz("mo", "Asia/Macao");
        Tz("mq", "America/Martinique");
        Tz("mt", "Europe/Malta");
        Tz("mu", "Indian/Mauritius");
        Tz("mv", "Indian/Maldives");
        Tz("mw", "Africa/Lilongwe");
        Tz("mx", "America/Mexico_City");
        Tz("my", "Asia/Kuala_Lumpur");
        Tz("na", "Africa/Windhoek");
        Tz("ne", "Africa/Niamey");
        Tz("ng", "Africa/Lagos");
        Tz("ni", "America/Managua");
        Tz("nl", "Europe/Amsterdam");
        Tz("no", "Europe/Oslo");
        Tz("np", "Asia/Kathmandu");
        Tz("nz", "Pacific/Aukland");
        Tz("om", "Asia/Muscat");
        Tz("pa", "America/Panama");
        Tz("pe", "America/Lima");
        Tz("pg", "Pacific/Port_Moresby");
        Tz("ph", "Asia/Manila");
        Tz("pk", "Asia/Karachi");
        Tz("pl", "Europe/Warsaw");
        Tz("pr", "America/Puerto_Rico");
        Tz("pt", "Europe/Lisbon");
        Tz("py", "America/Asuncion");
        Tz("qa", "Asia/Qatar");
        Tz("ro", "Europe/Bucharest");
        Tz("rs", "Europe/Belgrade");
        Tz("rw", "Africa/Kigali");
        Tz("sa", "Asia/Riyadh");
        Tz("sd", "Africa/Khartoum");
        Tz("se", "Europe/Stockholm");
        Tz("sg", "Asia/Singapore");
        Tz("si", "Europe/Ljubljana");
        Tz("sk", "Europe/Bratislava");
        Tz("sl", "Africa/Freetown");
        Tz("so", "Africa/Mogadishu");
        Tz("sr", "America/Paramaribo");
        Tz("sv", "America/El_Salvador");
        Tz("sy", "Asia/Damascus");
        Tz("sz", "Africa/Mbabane");
        Tz("td", "Africa/Ndjamena");
        Tz("tg", "Africa/Lome");
        Tz("th", "Asia/Bangkok");
        Tz("tj", "Asia/Dushanbe");
        Tz("tm", "Asia/Ashgabat");
        Tz("tn", "Africa/Tunis");
        Tz("to", "Pacific/Tongatapu");
        Tz("tr", "Asia/Istanbul");
        Tz("tw", "Asia/Taipei");
        Tz("tz", "Africa/Dar_es_Salaam");
        Tz("ua", "Europe/Kiev");
        Tz("ug", "Africa/Kampala");
        Tz("uk", "Europe/London", true);
        Tz("uy", "America/Montevideo");
        Tz("uz", "Asia/Tashkent");
        Tz("ve", "America/Caracas");
        Tz("vn", "Asia/Hanoi");
        Tz("za", "Africa/Johannesburg");
        Tz("zm", "Africa/Lusaka");
        Tz("zw", "Africa/Harare");
    }
#pragma warning restore CA1810

    // Java's ZoneId.of(id), giving null where it would throw (the id isn't known).
    private static TimeZoneInfo? FindZone(string id) => Zones.GetOrAdd(id, static key =>
    {
        if (string.Equals(key, "UTC", StringComparison.Ordinal))
        {
            return TimeZoneInfo.Utc;
        }
        try
        {
#if NETFRAMEWORK
            // .NET Framework knows only Windows names: an IANA name is looked up by its Windows
            // name (WindowsTimeZones), and other names aren't known (as the JVM doesn't know them).
            var windowsId = WindowsTimeZones.WindowsId(key);
            return windowsId is null ? null : TimeZoneInfo.FindSystemTimeZoneById(windowsId);
#else
            return TimeZoneInfo.FindSystemTimeZoneById(key);
#endif
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or System.Security.SecurityException)
        {
            return null;
        }
    });

    // The moment of a number of seconds since 1970, within DateTimeOffset's range.
    private static DateTimeOffset Instant(long secondsSinceEpoch)
    {
        const long Min = -62135596800L; // 0001-01-01T00:00:00Z
        const long Max = 253402300799L; // 9999-12-31T23:59:59Z
        return DateTimeOffset.FromUnixTimeSeconds(Math.Min(Max, Math.Max(Min, secondsSinceEpoch)));
    }

    private static long EpochSeconds(DateTimeValue date) =>
        date.SecondsSinceEpoch().ToLong();

    /// <summary>
    /// The conventional short name of a timezone, such as "PDT", for a date and time (with its
    /// timezone) in a country or IANA timezone; otherwise the numeric timezone; or "" if the
    /// value has no timezone.
    /// </summary>
    /// <param name="date">The date and time.</param>
    /// <param name="place">A two-letter country code or an IANA timezone name.</param>
    public static string GetTimeZoneNameForDate(DateTimeValue date, string place)
    {
        if (!date.HasTimezone)
        {
            return "";
        }
        TimeZoneInfo? referenceTimezone = null;
        if (place.StartsWith("America/", StringComparison.Ordinal))
        {
            place = "us";
        }
        switch (place)
        {
            case "us":
                referenceTimezone = FindZone("America/New_York");
                break;
            case "uk":
            case "gb":
                referenceTimezone = FindZone("Europe/London");
                break;
        }
        if (referenceTimezone is null && place.StartsWith("Europe/", StringComparison.Ordinal))
        {
            // SAXON-BUGS.md 52: the Java's ZoneId.of throws for an unknown name.
            referenceTimezone = FindZone(place);
        }
        if (referenceTimezone is null)
        {
            return FormatTimeZoneOffset(date);
        }
        var summerTime = InDaylightTime(referenceTimezone, EpochSeconds(date));
        var tzMinutes = date.TimezoneInMinutes;
        if (summerTime)
        {
            return tzMinutes switch
            {
                330 => "IST",
                120 => "CEST",
                60 => "BST",
                0 => "GMT",
                -240 => "EDT",
                -300 => "CDT",
                -360 => "MDT",
                -420 => "PDT",
                -480 => "AKDT",
                -540 => "HDT",
                _ => FormatTimeZoneOffset(date),
            };
        }
        return tzMinutes switch
        {
            330 => "IST",
            60 => "CET",
            0 => "GMT",
            -300 => "EST",
            -360 => "CST",
            -420 => "MST",
            -480 => "PST",
            -540 => "AKST",
            -600 => "HST",
            _ => FormatTimeZoneOffset(date),
        };
    }

    /// <summary>A value's timezone in numeric form, such as "+03:00" (or "Z" for "+00:00").</summary>
    /// <param name="timeValue">The value.</param>
    public static string FormatTimeZoneOffset(DateTimeValue timeValue)
    {
        var tb = TwineBuilder.Make(16);
        tb = CalendarValue.AppendTimezone(timeValue.TimezoneInMinutes, tb);
        return tb.ToString();
    }

    /// <summary>
    /// The IANA name of the country's timezone that has the value's timezone at that moment,
    /// followed by "*" if the moment is in summer time; otherwise the numeric timezone; or "" if
    /// the value has no timezone.
    /// </summary>
    /// <param name="date">The date and time.</param>
    /// <param name="country">The two-letter country code.</param>
    public static string GetOlsonTimeZoneName(DateTimeValue date, string country)
    {
        if (!date.HasTimezone)
        {
            return "";
        }
        if (!IdForCountry.TryGetValue(country.ToLowerInvariant(), out var possibleIds))
        {
            return FormatTimeZoneOffset(date);
        }
        // SAXON-BUGS.md 52: the Java's ZoneId.of throws for the table's names that aren't
        // timezones; the port passes over them.
        var exampleZone = FindZone(possibleIds[0]) ?? TimeZoneInfo.Utc;
        var inSummerTime = InDaylightTime(exampleZone, EpochSeconds(date));
        var tzMinutes = date.TimezoneInMinutes;
        foreach (var olson in possibleIds)
        {
            var possibleTimeZone = FindZone(olson);
            if (possibleTimeZone is not null && GetOffsetInSecondsAtDateTime(possibleTimeZone, date) == tzMinutes * 60)
            {
                return inSummerTime ? olson + "*" : olson;
            }
        }
        return FormatTimeZoneOffset(date);
    }

    /// <summary>
    /// Whether a date and time is in summer time in a country or IANA timezone, or null if
    /// there's nothing known about the country.
    /// </summary>
    /// <param name="date">The date and time.</param>
    /// <param name="region">A two-letter country code (for a country with several timezones,
    /// one of them is used) or an IANA timezone name.</param>
    public static bool? InSummerTime(DateTimeValue date, string region)
    {
        string olsonName;
        if (region.Length == 2)
        {
            if (!IdForCountry.TryGetValue(region.ToLowerInvariant(), out var possibleIds))
            {
                return null;
            }
            olsonName = possibleIds[0];
        }
        else
        {
            olsonName = region;
        }
        var zone = OlsonZoneOrUtc(olsonName);
        return InDaylightTime(zone, EpochSeconds(date));
    }

    private static TimeZoneInfo OlsonZoneOrUtc(string olsonName) => FindZone(olsonName) ?? TimeZoneInfo.Utc;

    private static bool InDaylightTime(TimeZoneInfo zone, long secondsSinceEpoch) =>
        zone.IsDaylightSavingTime(Instant(secondsSinceEpoch));

    /// <summary>
    /// The offset from UTC, in seconds, of an IANA timezone at a moment (taken as UTC if it has
    /// no timezone); 0 if the timezone isn't known.
    /// </summary>
    /// <param name="date">The moment.</param>
    /// <param name="olsonName">The IANA timezone name, such as "Europe/Lisbon".</param>
    public static int CivilTimeOffsetInSeconds(DateTimeValue date, string olsonName)
    {
        return GetOffsetInSecondsAtDateTime(OlsonZoneOrUtc(olsonName), date);
    }

    /// <summary>The timezone with an IANA name, or null if it isn't known.</summary>
    /// <param name="olsonName">The IANA timezone name, such as "Europe/London".</param>
    public static TimeZoneInfo? GetNamedTimeZone(string olsonName)
    {
        return FindZone(olsonName);
    }

    /// <summary>The offset from UTC, in seconds, of a timezone at a moment.</summary>
    /// <param name="zone">The timezone.</param>
    /// <param name="dateTime">The moment.</param>
    public static int GetOffsetInSecondsAtDateTime(TimeZoneInfo zone, DateTimeValue dateTime)
    {
        return GetOffsetInSeconds(zone, EpochSeconds(dateTime));
    }

    /// <summary>
    /// The offset from UTC, in seconds, of a timezone at a number of seconds since 1970 (Java's
    /// <c>TimeZone.getOffset</c>, in seconds).
    /// </summary>
    /// <param name="zone">The timezone.</param>
    /// <param name="secondsSinceEpoch">The moment.</param>
    public static int GetOffsetInSeconds(TimeZoneInfo zone, long secondsSinceEpoch) =>
        (int)(zone ?? throw new ArgumentNullException(nameof(zone))).GetUtcOffset(Instant(secondsSinceEpoch)).TotalSeconds;
}
