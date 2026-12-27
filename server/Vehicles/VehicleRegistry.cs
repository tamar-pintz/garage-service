using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;

namespace GarageService.Vehicles;

public class VehicleRegistryUnavailableException(Exception inner)
    : Exception("The vehicle registry is unavailable", inner);

// הפנייה למאגר הרכב של משרד התחבורה ב-data.gov.il
public class VehicleRegistry(HttpClient http, IMemoryCache cache)
{
    // הכתובת קבועה. מהמשתמש מגיעות רק ספרות, ולכן אי אפשר לכוון את השרת לאתר אחר
    private const string SearchUrl =
        "https://data.gov.il/api/3/action/datastore_search" +
        "?resource_id=053cea08-09bc-40ec-8f7a-156f0677aff3&limit=1&filters=";

    private const int MaxTextLength = 100;
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(15);

    // חיפוש: תמיד פנייה חיה. plate הוא תוצאה של PlateNumber.Normalize. מחזיר null אם הרכב לא נמצא
    public async Task<Vehicle?> FindAsync(string plate, CancellationToken cancellationToken)
    {
        var vehicle = await FetchAsync(plate, cancellationToken);
        if (vehicle is not null)
        {
            cache.Set(CacheKey(plate), vehicle, CacheTime);
        }

        return vehicle;
    }

    // שמירת טיפול: משתמשת בתוצאת החיפוש האחרונה, כדי שתקלה רגעית במאגר לא תפיל אותה
    public async Task<Vehicle?> FindForSaveAsync(string plate, CancellationToken cancellationToken) =>
        cache.Get<Vehicle>(CacheKey(plate)) ?? await FindAsync(plate, cancellationToken);

    private async Task<Vehicle?> FetchAsync(string plate, CancellationToken cancellationToken)
    {
        var number = int.Parse(plate);
        var filters = Uri.EscapeDataString($$"""{"mispar_rechev":{{number}}}""");

        try
        {
            // זורק חריגה גם כשקוד התשובה אינו הצלחה, וגם כשהתשובה גדולה מהמותר
            var json = await http.GetByteArrayAsync(SearchUrl + filters, cancellationToken);
            return ReadVehicle(json, plate, number);
        }
        // ביטול שלא הגיע מהמשתמש הוא timeout
        catch (Exception e) when (e is HttpRequestException or JsonException ||
                                  (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new VehicleRegistryUnavailableException(e);
        }
    }

    // גם תשובת המאגר היא קלט לא אמין. מבנה שגוי נחשב תקלה במאגר, וערך לא סביר בשדה נחשב חסר
    private static Vehicle? ReadVehicle(byte[] json, string plate, int number)
    {
        var response = JsonSerializer.Deserialize<SearchResponse>(json);
        if (response is not { Success: true, Result.Records: { } records })
        {
            throw new JsonException("Unexpected registry response");
        }

        if (records.Length == 0)
        {
            return null;
        }

        var record = records[0];
        if (record?.Plate != number)
        {
            throw new JsonException("The registry returned a different vehicle");
        }

        return new Vehicle(
            plate,
            CleanText(record.Manufacturer),
            CleanText(record.Model),
            CleanText(record.Trim),
            record.Year is >= 1900 and <= 2100 ? record.Year : null,
            CleanText(record.Color),
            CleanText(record.Fuel),
            DateOnly.TryParseExact(record.TestValidUntil, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) ? date : null);
    }

    private static string? CleanText(string? value)
    {
        var text = value?.Trim();
        return text is { Length: > 0 and <= MaxTextLength } ? text : null;
    }

    private static string CacheKey(string plate) => $"vehicle:{plate}";

    private record SearchResponse(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("result")] SearchResult? Result);

    private record SearchResult([property: JsonPropertyName("records")] RegistryRecord?[]? Records);

    // רק השדות הנחוצים. מספר שלדה וסוג בעלות מופיעים בתשובה, ובכוונה לא נקראים
    private record RegistryRecord(
        [property: JsonPropertyName("mispar_rechev")] int? Plate,
        [property: JsonPropertyName("tozeret_nm")] string? Manufacturer,
        [property: JsonPropertyName("kinuy_mishari")] string? Model,
        [property: JsonPropertyName("ramat_gimur")] string? Trim,
        [property: JsonPropertyName("shnat_yitzur")] int? Year,
        [property: JsonPropertyName("tzeva_rechev")] string? Color,
        [property: JsonPropertyName("sug_delek_nm")] string? Fuel,
        [property: JsonPropertyName("tokef_dt")] string? TestValidUntil);
}
