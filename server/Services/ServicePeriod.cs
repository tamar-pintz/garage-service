using System.Globalization;
using GarageService.Data;

namespace GarageService.Services;

// תקופה לסינון טיפולים. משותפת לדשבורד ולרשימה, כדי ששניהם יספרו בדיוק אותם טיפולים
public record ServicePeriod(DateTime? StartUtc, DateTime? EndUtc)
{
    private const int MinYear = 2000;
    private const int MaxYear = 2100;

    private static readonly TimeZoneInfo Israel = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");

    // כל אחד מהתאריכים הוא רשות. בלי שניהם התקופה היא "הכול". מחזיר הודעת שגיאה, או null כשהקלט תקין
    public static string? TryCreate(string? from, string? to, out ServicePeriod period)
    {
        period = new ServicePeriod(null, null);

        if (!TryReadDate(from, out var first) || !TryReadDate(to, out var last))
        {
            return $"התאריך אינו תקין. יש לבחור תאריך בין השנים {MinYear} ל-{MaxYear}.";
        }
        if (first > last) return "תאריך ההתחלה מאוחר מתאריך הסיום.";

        // יום הסיום כלול, ולכן הגבול הוא תחילת היום שאחריו
        period = new ServicePeriod(StartOfDayUtc(first), StartOfDayUtc(last?.AddDays(1)));
        return null;
    }

    public IQueryable<ServiceRecord> Filter(IQueryable<ServiceRecord> records)
    {
        if (StartUtc is { } start) records = records.Where(r => r.CreatedAtUtc >= start);
        if (EndUtc is { } end) records = records.Where(r => r.CreatedAtUtc < end);
        return records;
    }

    // היום הראשון בחודש שבו חל הזמן לפי שעון ישראל
    public static DateOnly MonthInIsrael(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, Israel);
        return new DateOnly(local.Year, local.Month, 1);
    }

    private static bool TryReadDate(string? text, out DateOnly? date)
    {
        date = null;
        if (string.IsNullOrEmpty(text)) return true;
        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            || parsed.Year is < MinYear or > MaxYear)
        {
            return false;
        }

        date = parsed;
        return true;
    }

    // היום מתחיל בחצות בישראל. ההפרש מ-UTC משתנה בין שעון קיץ לחורף
    private static DateTime? StartOfDayUtc(DateOnly? date) =>
        date is { } day ? TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Israel) : null;
}
