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
        var client = await _app.CreateLoggedInClient("manager");

        var summary = await GetSummary(client, "");

        Assert.Equal(8, summary.ServiceCount);
        Assert.Equal(6, summary.VehicleCount);
        Assert.Equal(["20628202", "22940201"], summary.RepeatVehicles.Select(v => v.Plate).Order());
        Assert.All(summary.RepeatVehicles, v => Assert.Equal(2, v.ServiceCount));
        Assert.Contains(summary.RepeatVehicles, v => v.Model == "IGNIS" && v.Year == 2018);
    }

    [Theory]
    [InlineData("?from=2026-12-01&to=2026-12-07", 3, 3, 0)]
    [InlineData("?from=2026-12-07&to=2026-12-07", 1, 1, 0)]
    [InlineData("?from=2026-12-03&to=2026-12-21", 6, 5, 1)]
    [InlineData("?from=2026-12-21", 2, 2, 0)]
    [InlineData("?to=2026-12-01", 1, 1, 0)]
    [InlineData("?from=2025-01-01&to=2025-01-31", 0, 0, 0)]
    public async Task Period_applies_to_the_summary_and_to_the_list(string query, int services, int vehicles, int repeats)
    {
        var client = await _app.CreateLoggedInClient("manager");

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
        var client = await _app.CreateLoggedInClient("manager");
        var start = DateTimeOffset.Parse(first).UtcDateTime;
        var end = DateTimeOffset.Parse(last).UtcDateTime;
        AddServices(start.AddSeconds(-1), start, end, end.AddSeconds(1));

        var query = $"?from={day}&to={day}";

        Assert.Equal([end, start], (await GetList(client, query)).Select(s => s.CreatedAtUtc));
        Assert.Equal(2, (await GetSummary(client, query)).ServiceCount);
    }

    [Fact]
    public async Task List_combines_search_and_period()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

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
        var client = await _app.CreateLoggedInClient("manager");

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
