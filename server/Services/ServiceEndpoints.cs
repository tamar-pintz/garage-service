using System.Security.Claims;
using GarageService.Auth;
using GarageService.Data;
using GarageService.Vehicles;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GarageService.Services;

// רק מה שהמשתמש קובע. פרטי הרכב, היוצר והתאריך נקבעים בשרת, ואם נשלחו מתעלמים מהם
public record SaveServiceRequest(
    Guid? ClientRequestId, string? Plate, string? FaultDescription, string? TreatmentDescription, string? Signature);

public record SavedService(Guid Id);

public record ServiceSummary(
    Guid Id, string Plate, string? Manufacturer, string? Model, int? Year,
    string FaultDescription, string TreatmentDescription, DateTime CreatedAtUtc, string CreatedBy);

public record ServiceDetails(
    Guid Id, Vehicle Vehicle,
    string FaultDescription, string TreatmentDescription, DateTime CreatedAtUtc, string CreatedBy);

public static class ServiceEndpoints
{
    private const int MinTextLength = 3;
    private const int MaxTextLength = 2000;
    private const int MaxSearchLength = 100;
    private const int SqliteUniqueViolation = 2067;

    // אין נתיב לעריכה או למחיקה: טיפול חתום הוא סופי
    public static void MapServices(this WebApplication app)
    {
        var services = app.MapGroup("/api/services");
        services.MapPost("", Save).RequireRateLimiting(AuthSetup.SaveRateLimit);
        services.MapGet("", GetList);
        services.MapGet("/{id:guid}", GetDetails);
        services.MapGet("/{id:guid}/signature", GetSignature);
    }

    private static async Task<IResult> Save(
        SaveServiceRequest request, ClaimsPrincipal user, AppDbContext db, VehicleRegistry registry,
        ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        var plate = PlateNumber.Normalize(request.Plate);
        var fault = CleanText(request.FaultDescription);
        var treatment = CleanText(request.TreatmentDescription);
        var signature = SignatureImage.Parse(request.Signature);

        if (request.ClientRequestId is not { } requestId || requestId == Guid.Empty)
        {
            return BadRequest("הבקשה אינה תקינה. יש לפתוח טופס חדש ולנסות שוב.");
        }
        if (plate is null) return BadRequest(PlateNumber.InvalidMessage);
        if (fault is null) return BadRequest("יש לתאר את התקלה, ב-3 עד 2,000 תווים.");
        if (treatment is null) return BadRequest("יש לתאר את הטיפול, ב-3 עד 2,000 תווים.");
        if (signature is null) return BadRequest("החתימה חסרה או אינה תקינה. יש לנקות אותה ולחתום שוב.");

        var record = new ServiceRecord
        {
            Id = Guid.NewGuid(),
            ClientRequestId = requestId,
            Plate = plate,
            FaultDescription = fault,
            TreatmentDescription = treatment,
            SignaturePng = signature,
            CreatedByUserId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
        };

        // ניסיון חוזר של טופס שכבר נשמר לא תלוי במאגר הרכב
        if (await FindSaved(db, requestId) is { } saved)
        {
            return RepeatedSave(saved, record);
        }

        var logger = loggerFactory.CreateLogger("GarageService.Services");
        Vehicle? vehicle;
        try
        {
            vehicle = await registry.FindForSaveAsync(plate, cancellationToken);
        }
        catch (VehicleRegistryUnavailableException e)
        {
            logger.LogWarning(e, "Vehicle lookup failed while saving");
            return VehicleEndpoints.RegistryUnavailable();
        }
        if (vehicle is null) return VehicleEndpoints.VehicleNotFound();

        record.Manufacturer = vehicle.Manufacturer;
        record.Model = vehicle.Model;
        record.Trim = vehicle.Trim;
        record.Year = vehicle.Year;
        record.Color = vehicle.Color;
        record.Fuel = vehicle.Fuel;
        record.TestValidUntil = vehicle.TestValidUntil;
        record.CreatedAtUtc = DateTime.UtcNow;

        db.ServiceRecords.Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        // שתי שמירות של אותו טופס הגיעו יחד. האינדקס הייחודי במסד מאפשר רק אחת
        catch (DbUpdateException e) when (
            e.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueViolation })
        {
            return RepeatedSave((await FindSaved(db, requestId))!, record);
        }

        logger.LogInformation("Service {ServiceId} created by user {UserId}", record.Id, record.CreatedByUserId);
        return Results.Created($"/api/services/{record.Id}", new SavedService(record.Id));
    }

    private static Task<ServiceRecord?> FindSaved(AppDbContext db, Guid requestId) =>
        db.ServiceRecords.AsNoTracking().SingleOrDefaultAsync(r => r.ClientRequestId == requestId);

    // אותו תוכן: מחזירים את הטיפול הקיים. תוכן אחר: אומרים שהשינוי לא נשמר, ולא מדווחים על הצלחה
    private static IResult RepeatedSave(ServiceRecord saved, ServiceRecord sent)
    {
        var isSame = saved.CreatedByUserId == sent.CreatedByUserId
            && saved.Plate == sent.Plate
            && saved.FaultDescription == sent.FaultDescription
            && saved.TreatmentDescription == sent.TreatmentDescription
            && saved.SignaturePng.AsSpan().SequenceEqual(sent.SignaturePng);

        return isSame
            ? Results.Ok(new SavedService(saved.Id))
            : Results.Conflict(new ErrorResponse(
                "הטופס הזה כבר נשמר בניסיון קודם, והשינויים שנעשו אחריו לא נשמרו. הטיפול מופיע במסך הטיפולים."));
    }

    private static async Task<IResult> GetList(
        string? search, string? from, string? to, AppDbContext db, CancellationToken cancellationToken)
    {
        if (ServicePeriod.TryCreate(from, to, out var period) is { } error) return BadRequest(error);
        var records = period.Filter(db.ServiceRecords.AsNoTracking());

        var text = search?.Trim().ToLowerInvariant();
        if (text?.Length > MaxSearchLength) return BadRequest("החיפוש ארוך מדי. אפשר להזין עד 100 תווים.");
        if (!string.IsNullOrEmpty(text))
        {
            // כך 229-40-201 מוצא את 22940201. כשיש רק מקפים, אין לחפש מחרוזת ריקה שמתאימה לכול
            var plate = text.Replace("-", "").Replace(" ", "");
            records = records.Where(r =>
                (plate != "" && r.Plate.Contains(plate)) ||
                r.Manufacturer!.ToLower().Contains(text) ||
                r.Model!.ToLower().Contains(text) ||
                r.FaultDescription.ToLower().Contains(text) ||
                r.TreatmentDescription.ToLower().Contains(text));
        }

        // בלי תמונות החתימה. הן נטענות רק במסך הפרטים
        return Results.Ok(await records
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new ServiceSummary(
                r.Id, r.Plate, r.Manufacturer, r.Model, r.Year,
                r.FaultDescription, r.TreatmentDescription, r.CreatedAtUtc, r.CreatedByUser!.DisplayName))
            .ToListAsync(cancellationToken));
    }

    private static async Task<IResult> GetDetails(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        var details = await db.ServiceRecords
            .Where(r => r.Id == id)
            .Select(r => new ServiceDetails(
                r.Id,
                new Vehicle(r.Plate, r.Manufacturer, r.Model, r.Trim, r.Year, r.Color, r.Fuel, r.TestValidUntil),
                r.FaultDescription, r.TreatmentDescription, r.CreatedAtUtc, r.CreatedByUser!.DisplayName))
            .SingleOrDefaultAsync(cancellationToken);

        return details is null ? ServiceNotFound() : Results.Ok(details);
    }

    private static async Task<IResult> GetSignature(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        var png = await db.ServiceRecords
            .Where(r => r.Id == id)
            .Select(r => r.SignaturePng)
            .SingleOrDefaultAsync(cancellationToken);

        return png is null ? ServiceNotFound() : Results.File(png, "image/png");
    }

    private static string? CleanText(string? value)
    {
        var text = value?.Trim();
        return text is { Length: >= MinTextLength and <= MaxTextLength } ? text : null;
    }

    private static IResult BadRequest(string message) => Results.BadRequest(new ErrorResponse(message));

    private static IResult ServiceNotFound() => Results.NotFound(new ErrorResponse("הטיפול לא נמצא."));
}
