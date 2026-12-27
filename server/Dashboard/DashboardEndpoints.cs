using System.Globalization;
using GarageService.Auth;
using GarageService.Data;
using GarageService.Services;
using Microsoft.EntityFrameworkCore;

namespace GarageService.Dashboard;

public record RepeatVehicle(string Plate, string? Manufacturer, string? Model, int? Year, int ServiceCount);

// Month בתבנית yyyy-MM
public record MonthCount(string Month, int ServiceCount);

public record DashboardSummary(
    int ServiceCount, int VehicleCount, List<RepeatVehicle> RepeatVehicles, List<MonthCount> Months);

public static class DashboardEndpoints
{
    public static void MapDashboard(this WebApplication app)
    {
        app.MapGet("/api/dashboard", GetSummary).RequireAuthorization(AuthSetup.ManagerOnly);
    }

    private static async Task<IResult> GetSummary(
        string? from, string? to, AppDbContext db, CancellationToken cancellationToken)
    {
        if (ServicePeriod.TryCreate(from, to, out var period) is { } error)
        {
            return Results.BadRequest(new ErrorResponse(error));
        }

        // שאילתה אחת לכל המדדים, כדי שלא יסתרו זה את זה אם נשמר טיפול באמצע
        var services = await period.Filter(db.ServiceRecords)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new { r.Plate, r.Manufacturer, r.Model, r.Year, r.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        var vehicles = services.GroupBy(s => s.Plate).ToList();

        // רכב שחזר עשוי להעיד על תיקון שלא הצליח. פרטי הרכב הם מהטיפול האחרון שלו
        var repeatVehicles = vehicles
            .Where(v => v.Count() > 1)
            .OrderByDescending(v => v.Count())
            .Select(v => new RepeatVehicle(v.Key, v.First().Manufacturer, v.First().Model, v.First().Year, v.Count()))
            .ToList();

        var months = CountByMonth(services.Select(s => s.CreatedAtUtc).ToList(), period);
        return Results.Ok(new DashboardSummary(services.Count, vehicles.Count, repeatVehicles, months));
    }

    // כולל חודשים בלי טיפולים, כדי שחודש חלש ייראה בגרף ולא ייעלם ממנו
    private static List<MonthCount> CountByMonth(List<DateTime> times, ServicePeriod period)
    {
        if (times.Count == 0) return [];

        var counts = times.GroupBy(ServicePeriod.MonthInIsrael).ToDictionary(g => g.Key, g => g.Count());
        var first = period.StartUtc is { } start ? ServicePeriod.MonthInIsrael(start) : counts.Keys.Min();

        // עד סוף התקופה, ולא מעבר לחודש הנוכחי
        var now = DateTime.UtcNow;
        var end = period.EndUtc is { } periodEnd && periodEnd < now ? periodEnd.AddTicks(-1) : now;
        var last = ServicePeriod.MonthInIsrael(end);
        if (counts.Keys.Max() > last) last = counts.Keys.Max();

        var months = new List<MonthCount>();
        for (var month = first; month <= last; month = month.AddMonths(1))
        {
            months.Add(new MonthCount(
                month.ToString("yyyy-MM", CultureInfo.InvariantCulture), counts.GetValueOrDefault(month)));
        }
        return months;
    }
}
