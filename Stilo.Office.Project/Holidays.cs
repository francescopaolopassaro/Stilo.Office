using System.Globalization;

namespace Stilo.Office.Project;

public sealed record HolidayDay(DateTime Date, string Id);

/// <summary>A region inside a country with its own public holidays (Land, comunidad, canton, city of the patron saint, nation of the UK, state...).</summary>
public sealed record HolidayRegion(string Code, string Name);

/// <summary>National public holidays by country, computed for any year (Easter-based days included). The id of each holiday is translated by the caller.</summary>
public static class HolidayCatalog
{
    private delegate DateTime Rule(int year);

    private static Rule Fixed(int m, int d) => y => new DateTime(y, m, d);
    private static Rule Easter(int offset) => y => EasterSunday(y).AddDays(offset);
    private static Rule Nth(int month, DayOfWeek dow, int n) => y =>
    {
        var d = new DateTime(y, month, 1);
        while (d.DayOfWeek != dow) d = d.AddDays(1);
        return d.AddDays(7 * (n - 1));
    };
    private static Rule Last(int month, DayOfWeek dow) => y =>
    {
        var d = new DateTime(y, month, DateTime.DaysInMonth(y, month));
        while (d.DayOfWeek != dow) d = d.AddDays(-1);
        return d;
    };

    private static readonly Dictionary<string, (string Id, Rule Rule)[]> Rules = new()
    {
        ["IT"] = [("newYear", Fixed(1, 1)), ("epiphany", Fixed(1, 6)), ("easter", Easter(0)), ("easterMonday", Easter(1)), ("liberation", Fixed(4, 25)), ("labour", Fixed(5, 1)), ("republic", Fixed(6, 2)), ("assumption", Fixed(8, 15)), ("allSaints", Fixed(11, 1)), ("immaculate", Fixed(12, 8)), ("christmas", Fixed(12, 25)), ("stStephen", Fixed(12, 26))],
        ["DE"] = [("newYear", Fixed(1, 1)), ("goodFriday", Easter(-2)), ("easterMonday", Easter(1)), ("labour", Fixed(5, 1)), ("ascension", Easter(39)), ("whitMonday", Easter(50)), ("unityDay", Fixed(10, 3)), ("christmas", Fixed(12, 25)), ("stStephen", Fixed(12, 26))],
        ["FR"] = [("newYear", Fixed(1, 1)), ("easterMonday", Easter(1)), ("labour", Fixed(5, 1)), ("victoryEurope", Fixed(5, 8)), ("ascension", Easter(39)), ("whitMonday", Easter(50)), ("bastille", Fixed(7, 14)), ("assumption", Fixed(8, 15)), ("allSaints", Fixed(11, 1)), ("armistice", Fixed(11, 11)), ("christmas", Fixed(12, 25))],
        ["ES"] = [("newYear", Fixed(1, 1)), ("epiphany", Fixed(1, 6)), ("goodFriday", Easter(-2)), ("labour", Fixed(5, 1)), ("assumption", Fixed(8, 15)), ("hispanic", Fixed(10, 12)), ("allSaints", Fixed(11, 1)), ("constitution", Fixed(12, 6)), ("immaculate", Fixed(12, 8)), ("christmas", Fixed(12, 25))],
        ["PT"] = [("newYear", Fixed(1, 1)), ("goodFriday", Easter(-2)), ("easter", Easter(0)), ("freedom", Fixed(4, 25)), ("labour", Fixed(5, 1)), ("corpusChristi", Easter(60)), ("portugalDay", Fixed(6, 10)), ("assumption", Fixed(8, 15)), ("republic", Fixed(10, 5)), ("allSaints", Fixed(11, 1)), ("restoration", Fixed(12, 1)), ("immaculate", Fixed(12, 8)), ("christmas", Fixed(12, 25))],
        ["GB"] = [("newYear", Fixed(1, 1)), ("goodFriday", Easter(-2)), ("easterMonday", Easter(1)), ("earlyMay", Nth(5, DayOfWeek.Monday, 1)), ("springBank", Last(5, DayOfWeek.Monday)), ("summerBank", Last(8, DayOfWeek.Monday)), ("christmas", Fixed(12, 25)), ("boxingDay", Fixed(12, 26))],
        ["US"] = [("newYear", Fixed(1, 1)), ("mlk", Nth(1, DayOfWeek.Monday, 3)), ("presidents", Nth(2, DayOfWeek.Monday, 3)), ("memorial", Last(5, DayOfWeek.Monday)), ("juneteenth", Fixed(6, 19)), ("independence", Fixed(7, 4)), ("laborDay", Nth(9, DayOfWeek.Monday, 1)), ("columbus", Nth(10, DayOfWeek.Monday, 2)), ("veterans", Fixed(11, 11)), ("thanksgiving", Nth(11, DayOfWeek.Thursday, 4)), ("christmas", Fixed(12, 25))],
        ["CH"] = [("newYear", Fixed(1, 1)), ("goodFriday", Easter(-2)), ("easterMonday", Easter(1)), ("ascension", Easter(39)), ("whitMonday", Easter(50)), ("swissNational", Fixed(8, 1)), ("christmas", Fixed(12, 25)), ("stStephen", Fixed(12, 26))],
        ["AT"] = [("newYear", Fixed(1, 1)), ("epiphany", Fixed(1, 6)), ("easterMonday", Easter(1)), ("labour", Fixed(5, 1)), ("ascension", Easter(39)), ("whitMonday", Easter(50)), ("corpusChristi", Easter(60)), ("assumption", Fixed(8, 15)), ("austriaNational", Fixed(10, 26)), ("allSaints", Fixed(11, 1)), ("immaculate", Fixed(12, 8)), ("christmas", Fixed(12, 25)), ("stStephen", Fixed(12, 26))],
    };

    private sealed record RegionDef(HolidayRegion Region, (string Id, Rule Rule)[] Extra, string[] Skip);
    private static RegionDef R(string code, string name, (string Id, Rule Rule)[] extra, params string[] skip) => new(new HolidayRegion(code, name), extra, skip);
    private static (string, Rule) X(string id, Rule rule) => (id, rule);
    private static readonly Rule[] None = [];

    private static readonly Dictionary<string, RegionDef[]> RegionRules = new()
    {
        ["IT"] =
        [
            R("RM", "Roma", [X("stPeterPaul", Fixed(6, 29))]), R("MI", "Milano", [X("stAmbrose", Fixed(12, 7))]), R("NA", "Napoli", [X("stJanuarius", Fixed(9, 19))]),
            R("TO", "Torino", [X("stJohnBaptist", Fixed(6, 24))]), R("FI", "Firenze", [X("stJohnBaptist", Fixed(6, 24))]), R("GE", "Genova", [X("stJohnBaptist", Fixed(6, 24))]),
            R("BO", "Bologna", [X("stPetronius", Fixed(10, 4))]), R("PA", "Palermo", [X("stRosalia", Fixed(7, 15))]), R("BA", "Bari", [X("stNicholas", Fixed(12, 6))]),
            R("VR", "Verona", [X("stZeno", Fixed(5, 21))]), R("TS", "Trieste", [X("stJustus", Fixed(11, 3))]), R("CA", "Cagliari", [X("stSaturninus", Fixed(10, 30))]),
            R("CT", "Catania", [X("stAgatha", Fixed(2, 5))]), R("PD", "Padova", [X("stAnthony", Fixed(6, 13))]),
        ],
        ["DE"] =
        [
            R("BW", "Baden-Württemberg", [X("epiphany", Fixed(1, 6)), X("corpusChristi", Easter(60)), X("allSaints", Fixed(11, 1))]),
            R("BY", "Bayern", [X("epiphany", Fixed(1, 6)), X("corpusChristi", Easter(60)), X("allSaints", Fixed(11, 1))]),
            R("BE", "Berlin", [X("womensDay", Fixed(3, 8))]),
            R("BB", "Brandenburg", [X("reformation", Fixed(10, 31))]),
            R("HB", "Bremen", [X("reformation", Fixed(10, 31))]),
            R("HH", "Hamburg", [X("reformation", Fixed(10, 31))]),
            R("HE", "Hessen", [X("corpusChristi", Easter(60))]),
            R("MV", "Mecklenburg-Vorpommern", [X("womensDay", Fixed(3, 8)), X("reformation", Fixed(10, 31))]),
            R("NI", "Niedersachsen", [X("reformation", Fixed(10, 31))]),
            R("NW", "Nordrhein-Westfalen", [X("corpusChristi", Easter(60)), X("allSaints", Fixed(11, 1))]),
            R("RP", "Rheinland-Pfalz", [X("corpusChristi", Easter(60)), X("allSaints", Fixed(11, 1))]),
            R("SL", "Saarland", [X("corpusChristi", Easter(60)), X("assumption", Fixed(8, 15)), X("allSaints", Fixed(11, 1))]),
            R("SN", "Sachsen", [X("reformation", Fixed(10, 31)), X("repentance", y => { var d = new DateTime(y, 11, 22); while (d.DayOfWeek != DayOfWeek.Wednesday) d = d.AddDays(-1); return d; })]),
            R("ST", "Sachsen-Anhalt", [X("epiphany", Fixed(1, 6)), X("reformation", Fixed(10, 31))]),
            R("SH", "Schleswig-Holstein", [X("reformation", Fixed(10, 31))]),
            R("TH", "Thüringen", [X("childrensDay", Fixed(9, 20)), X("reformation", Fixed(10, 31))]),
        ],
        ["ES"] =
        [
            R("AN", "Andalucía", [X("holyThursday", Easter(-3)), X("andalusiaDay", Fixed(2, 28))]),
            R("CT", "Cataluña", [X("easterMonday", Easter(1)), X("catalanDay", Fixed(9, 11)), X("stStephen", Fixed(12, 26))]),
            R("MD", "Madrid", [X("holyThursday", Easter(-3)), X("madridDay", Fixed(5, 2))]),
            R("VC", "Comunitat Valenciana", [X("stJoseph", Fixed(3, 19)), X("easterMonday", Easter(1)), X("valencianDay", Fixed(10, 9))]),
            R("PV", "País Vasco", [X("holyThursday", Easter(-3)), X("easterMonday", Easter(1))]),
            R("GA", "Galicia", [X("holyThursday", Easter(-3)), X("galiciaDay", Fixed(7, 25))]),
            R("CL", "Castilla y León", [X("holyThursday", Easter(-3)), X("castileDay", Fixed(4, 23))]),
            R("AR", "Aragón", [X("holyThursday", Easter(-3)), X("aragonDay", Fixed(4, 23))]),
        ],
        ["FR"] = [R("AM", "Alsace-Moselle", [X("goodFriday", Easter(-2)), X("stStephen", Fixed(12, 26))])],
        ["PT"] = [R("LX", "Lisboa", [X("stAnthony", Fixed(6, 13))]), R("PO", "Porto", [X("stJohnBaptist", Fixed(6, 24))])],
        ["GB"] =
        [
            R("SC", "Scotland", [X("jan2", Fixed(1, 2)), X("summerBank", Nth(8, DayOfWeek.Monday, 1)), X("stAndrew", Fixed(11, 30))], "easterMonday", "summerBank"),
            R("NI", "Northern Ireland", [X("stPatrick", Fixed(3, 17)), X("boyne", Fixed(7, 12))]),
        ],
        ["US"] =
        [
            R("CA", "California", [X("cesarChavez", Fixed(3, 31))]),
            R("TX", "Texas", [X("texasIndependence", Fixed(3, 2)), X("sanJacinto", Fixed(4, 21))]),
            R("MA", "Massachusetts", [X("patriotsDay", Nth(4, DayOfWeek.Monday, 3))]),
        ],
        ["CH"] =
        [
            R("ZH", "Zürich", [X("berchtold", Fixed(1, 2)), X("sechselaeuten", Nth(4, DayOfWeek.Monday, 3))]),
            R("BE", "Bern", [X("berchtold", Fixed(1, 2))]),
            R("GE", "Genève", [X("genevaFast", y => { var d = new DateTime(y, 9, 1); while (d.DayOfWeek != DayOfWeek.Sunday) d = d.AddDays(1); return d.AddDays(4); }), X("genevaRestoration", Fixed(12, 31))]),
            R("TI", "Ticino", [X("epiphany", Fixed(1, 6)), X("stJoseph", Fixed(3, 19)), X("corpusChristi", Easter(60)), X("stPeterPaul", Fixed(6, 29)), X("assumption", Fixed(8, 15)), X("allSaints", Fixed(11, 1)), X("immaculate", Fixed(12, 8))]),
        ],
        ["AT"] =
        [
            R("W", "Wien", [X("leopold", Fixed(11, 15))]), R("NO", "Niederösterreich", [X("leopold", Fixed(11, 15))]), R("OO", "Oberösterreich", [X("stFlorian", Fixed(5, 4))]),
            R("S", "Salzburg", [X("stRupert", Fixed(9, 24))]), R("T", "Tirol", [X("stJoseph", Fixed(3, 19))]), R("K", "Kärnten", [X("stJoseph", Fixed(3, 19)), X("plebiscite", Fixed(10, 10))]),
            R("ST", "Steiermark", [X("stJoseph", Fixed(3, 19))]), R("VB", "Vorarlberg", [X("stJoseph", Fixed(3, 19))]),
        ],
    };

    /// <summary>The regions of a country that have their own holidays (empty if none are covered).</summary>
    public static IReadOnlyList<HolidayRegion> Regions(string country) =>
        RegionRules.TryGetValue(country.ToUpperInvariant(), out var l) ? l.Select(r => r.Region).ToList() : [];

    public static string RegionName(string country, string? region) => Regions(country).FirstOrDefault(r => r.Code == region)?.Name ?? region ?? "";

    // Fixed-date holidays that move when they fall on a weekend: the United States observe them on the Friday before or the Monday after;
    // in the United Kingdom they go to the next weekday that is free (Christmas and Boxing Day push each other along).
    private static readonly Dictionary<string, HashSet<string>> Movable = new()
    {
        ["US"] = ["newYear", "juneteenth", "independence", "veterans", "christmas"],
        ["GB"] = ["newYear", "christmas", "boxingDay"],
    };

    private static List<HolidayDay> Shifted(string country, List<HolidayDay> days)
    {
        if (!Movable.TryGetValue(country, out var ids)) return days;
        var taken = days.Where(d => d.Date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Select(d => d.Date).ToHashSet();
        var res = new List<HolidayDay>();
        foreach (var h in days.OrderBy(h => h.Date))
        {
            if (!ids.Contains(h.Id) || h.Date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) { res.Add(h); continue; }
            DateTime to;
            if (country == "US") to = h.Date.DayOfWeek == DayOfWeek.Saturday ? h.Date.AddDays(-1) : h.Date.AddDays(1);
            else { to = h.Date.AddDays(1); while (to.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || taken.Contains(to)) to = to.AddDays(1); }
            taken.Add(to);
            res.Add(h with { Date = to });
        }
        return res;
    }

    public static IReadOnlyList<string> Countries => Rules.Keys.OrderBy(c => c).ToList();

    /// <summary>Name of the country in the language of the interface (falls back on the code).</summary>
    public static string CountryName(string code)
    {
        try { return new RegionInfo(code).DisplayName; } catch { return code; }
    }

    /// <summary>The holidays of the country in that year, with those of the region added (and the ones the region does not keep taken off), moved when they fall on a weekend where the country does so.</summary>
    public static IEnumerable<HolidayDay> For(string country, int year, string? region = null)
    {
        var code = country.ToUpperInvariant();
        if (!Rules.TryGetValue(code, out var list)) return [];
        var days = list.Select(r => new HolidayDay(r.Rule(year).Date, r.Id)).ToList();
        if (region != null && RegionRules.TryGetValue(code, out var regs) && regs.FirstOrDefault(r => r.Region.Code == region) is { } def)
        {
            days.RemoveAll(h => def.Skip.Contains(h.Id));
            foreach (var (id, rule) in def.Extra) if (!days.Any(h => h.Date == rule(year).Date && h.Id == id)) days.Add(new HolidayDay(rule(year).Date, id));
        }
        return Shifted(code, days).OrderBy(h => h.Date);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, string?, int), HashSet<DateTime>> Cache = new();

    public static bool IsHoliday(string country, DateTime d, string? region = null) =>
        Cache.GetOrAdd((country.ToUpperInvariant(), region, d.Year), k => For(k.Item1, k.Item3, k.Item2).Select(h => h.Date).ToHashSet()).Contains(d.Date);

    /// <summary>Country that matches the region of the current culture, or null.</summary>
    public static string? GuessCountry()
    {
        try { var c = RegionInfo.CurrentRegion.TwoLetterISORegionName.ToUpperInvariant(); return Rules.ContainsKey(c) ? c : null; } catch { return null; }
    }

    public static DateTime EasterSunday(int y)
    {
        var a = y % 19; var b = y / 100; var c = y % 100; var d = b / 4; var e = b % 4; var f = (b + 8) / 25; var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30; var i = c / 4; var k = c % 4; var l = (32 + 2 * e + 2 * i - h - k) % 7; var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31; var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateTime(y, month, day);
    }

    /// <summary>Adds the holidays of the country for the given years to the calendar, with their names. Returns how many were new.</summary>
    public static int Apply(WorkCalendar cal, string country, IEnumerable<int> years, Func<string, string> name, string? region = null)
    {
        var added = 0;
        foreach (var y in years)
            foreach (var h in For(country, y, region))
                if (cal.Holidays.Add(h.Date)) { cal.HolidayNames[h.Date] = name(h.Id); added++; }
        cal.Country = country.ToUpperInvariant(); cal.Region = region;
        return added;
    }

    /// <summary>Years to cover for a plan: from its start to its end, plus one.</summary>
    public static IEnumerable<int> YearsOf(ProjectPlan p)
    {
        var from = p.Start.Year;
        var to = Math.Max(p.Tasks.Count > 0 ? p.Tasks.Max(t => t.Finish).Year : from, from + 1);
        return Enumerable.Range(from, to - from + 1);
    }
}
