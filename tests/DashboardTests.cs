using System.Net;
using System.Net.Http.Json;
using GarageService.Dashboard;
using GarageService.Data;
using GarageService.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GarageService.Tests;

public sealed class DashboardTests : IDisposable
{
    private readonly TestApp _app = new();

    [Fact]
    public async Task All_time_summary_matches_the_sample_data()
    {
        var client = await _app.CreateLoggedInClient("מנהל");

        var summary = await GetSummary(client, "");

        Assert.Equal(16, summary.ServiceCount);
        Assert.Equal(6, summary.VehicleCount);
        Assert.Equal([("20628202", 4), ("22940201", 4), ("33529002", 3), ("3825033", 3)],
            summary.RepeatVehicles.Select(v => (v.Plate, v.ServiceCount)).OrderBy(v => v.Plate, StringComparer.Ordinal));
        Assert.Contains(summary.RepeatVehicles, v => v.Model == "IGNIS" && v.Year == 2018);
    }

    [Theory]
    [InlineData("?from=2026-12-01&to=2026-12-07", 3, 3, 0)]
    [InlineData("?from=2026-12-07&to=2026-12-07", 1, 1, 0)]
    [InlineData("?from=2026-12-03&to=2026-12-21", 6, 5, 1)]
    [InlineData("?from=2026-12-21", 2, 2, 0)]
    [InlineData("?to=2026-12-01", 9, 4, 4)]
    [InlineData("?from=2025-01-01&to=2025-01-31", 0, 0, 0)]
    public async Task Period_applies_to_the_summary_and_to_the_list(string query, int services, int vehicles, int repeats)
    {
        var client = await _app.CreateLoggedInClient("מנהל");

        var summary = await GetSummary(client, query);

        Assert.Equal((services, vehicles, repeats),
            (summary.ServiceCount, summary.VehicleCount, summary.RepeatVehicles.Count));
        Assert.Equal(services, (await GetList(client, query)).Count);
    }

    [Theory]
    // חורף: חצות בישראל היא 22:00 ב-UTC
    [InlineData("2025-01-15", "2025-01-14T22:00:00Z", "2025-01-15T21:59:59Z")]
    // קיץ: חצות בישראל היא 21:00 ב-UTC
    [InlineData("2025-07-15", "2025-07-14T21:00:00Z", "2025-07-15T20:59:59Z")]
    // יום המעבר לשעון קיץ, שיש בו 23 שעות
    [InlineData("2025-03-28", "2025-03-27T22:00:00Z", "2025-03-28T20:59:59Z")]
    public async Task Day_starts_and_ends_at_midnight_in_israel(string day, string first, string last)
    {
        var client = await _app.CreateLoggedInClient("מנהל");
        var start = DateTimeOffset.Parse(first).UtcDateTime;
        var end = DateTimeOffset.Parse(last).UtcDateTime;
        AddServices(start.AddSeconds(-1), start, end, end.AddSeconds(1));

        var query = $"?from={day}&to={day}";

        Assert.Equal([end, start], (await GetList(client, query)).Select(s => s.CreatedAtUtc));
        Assert.Equal(2, (await GetSummary(client, query)).ServiceCount);
    }

    [Fact]
    public async Task Months_follow_israel_time_and_include_empty_months()
    {
        var client = await _app.CreateLoggedInClient("מנהל");
        AddServices(
            // 31 בינואר בחצות פחות שנייה, ואז 1 בפברואר בחצות. שניהם עדיין 31 בינואר ב-UTC
            DateTimeOffset.Parse("2025-01-31T21:59:59Z").UtcDateTime,
            DateTimeOffset.Parse("2025-01-31T22:00:00Z").UtcDateTime,
            DateTimeOffset.Parse("2025-04-10T09:00:00Z").UtcDateTime,
            DateTimeOffset.Parse("2025-04-11T09:00:00Z").UtcDateTime);

        var summary = await GetSummary(client, "?from=2024-12-15&to=2025-05-31");

        Assert.Equal(
            [new("2024-12", 0), new("2025-01", 1), new("2025-02", 1), new("2025-03", 0), new("2025-04", 2), new("2025-05", 0)],
            summary.Months);
    }

    [Fact]
    public async Task Months_are_empty_when_the_period_has_no_services()
    {
        var client = await _app.CreateLoggedInClient("מנהל");

        Assert.Empty((await GetSummary(client, "?from=2025-01-01&to=2025-01-31")).Months);
    }

    [Fact]
    public async Task Months_add_up_to_the_service_count()
    {
        var client = await _app.CreateLoggedInClient("מנהל");

        var summary = await GetSummary(client, "");

        Assert.Equal([new("2026-10", 3), new("2026-11", 5), new("2026-12", 8)], summary.Months.Take(3));
        Assert.Equal(summary.ServiceCount, summary.Months.Sum(m => m.ServiceCount));
    }

    [Fact]
    public async Task List_combines_search_and_period()
    {
        var client = await _app.CreateLoggedInClient("מכונאי");

        var service = Assert.Single(await GetList(client, "?search=ignis&from=2026-12-10&to=2026-12-31"));

        Assert.Equal("22940201", service.Plate);
    }

    [Theory]
    [InlineData("?from=2026-12-07&to=2026-12-01", "מאוחר")]
    [InlineData("?from=2026-02-30", "אינו תקין")]
    [InlineData("?to=01/12/2026", "אינו תקין")]
    [InlineData("?from=abc", "אינו תקין")]
    [InlineData("?from=0001-01-01", "אינו תקין")]
    [InlineData("?to=9999-12-31", "אינו תקין")]
    public async Task Invalid_period_returns_400(string query, string message)
    {
        var client = await _app.CreateLoggedInClient("מנהל");

        foreach (var path in new[] { "/api/dashboard", "/api/services" })
        {
            var response = await client.GetAsync(path + query);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(message, (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);
        }
    }

    private static async Task<DashboardSummary> GetSummary(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<DashboardSummary>("/api/dashboard" + query))!;

    private static async Task<List<ServiceSummary>> GetList(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<ServiceSummary>>("/api/services" + query))!;

    // ישירות למסד, כי דרך ה-API התאריך תמיד נקבע לרגע השמירה
    private void AddServices(params DateTime[] times)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = db.Users.First().Id;
        db.ServiceRecords.AddRange(times.Select(time => new ServiceRecord
        {
            Id = Guid.NewGuid(),
            ClientRequestId = Guid.NewGuid(),
            Plate = "22940201",
            FaultDescription = "תקלה",
            TreatmentDescription = "טיפול",
            SignaturePng = [1],
            CreatedAtUtc = time,
            CreatedByUserId = userId,
        }));
        db.SaveChanges();
    }

    public void Dispose() => _app.Dispose();
}
