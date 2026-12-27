using System.Net;
using System.Net.Http.Json;
using GarageService.Vehicles;
using Microsoft.Extensions.DependencyInjection;

namespace GarageService.Tests;

public sealed class VehicleTests : IDisposable
{
    private readonly TestApp _app = new();

    [Theory]
    [InlineData("22940201", "22940201")]
    [InlineData("206-28-202", "20628202")]
    [InlineData(" 38 250-33 ", "3825033")]
    [InlineData("01234567", "1234567")]
    [InlineData("0123456", "0123456")]
    [InlineData(null, null)]
    [InlineData("123", null)]
    [InlineData("123456789", null)]
    [InlineData("אבג12345", null)]
    [InlineData("٢٢٩٤٠٢٠١", null)]
    public void Plate_is_normalized_or_rejected(string? input, string? expected)
    {
        Assert.Equal(expected, PlateNumber.Normalize(input));
    }

    [Fact]
    public async Task Vehicle_details_come_from_the_registry_without_private_fields()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        var response = await client.GetAsync("/api/vehicles/229-40-201");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new Vehicle("22940201", "סוזוקי יפן", "IGNIS", "GLX", 2018, "זהב מטאלי", "בנזין", new DateOnly(2027, 12, 31)),
            await response.Content.ReadFromJsonAsync<Vehicle>());
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("TEST-CHASSIS", body);
        Assert.DoesNotContain("baalut", body);

        var url = Assert.Single(_app.Registry.Requests);
        Assert.StartsWith("https://data.gov.il/api/3/action/datastore_search?", url);
        Assert.Contains("filters={\"mispar_rechev\":22940201}", Uri.UnescapeDataString(url));
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("אבג12345")]
    [InlineData("22940201}")]
    public async Task Invalid_plate_returns_400_without_calling_the_registry(string plate)
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        var response = await client.GetAsync("/api/vehicles/" + Uri.EscapeDataString(plate));

        await AssertError(response, HttpStatusCode.BadRequest, "7 או 8 ספרות");
        Assert.Empty(_app.Registry.Requests);
    }

    [Fact]
    public async Task Unknown_vehicle_returns_404()
    {
        _app.Registry.Body = """{"success": true, "result": {"records": []}}""";
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await client.GetAsync("/api/vehicles/99999999"), HttpStatusCode.NotFound, "לא נמצא במאגר");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, FakeRegistry.Ignis)]
    [InlineData(HttpStatusCode.Redirect, "")]
    [InlineData(HttpStatusCode.OK, "<html>blocked</html>")]
    [InlineData(HttpStatusCode.OK, "null")]
    [InlineData(HttpStatusCode.OK, """{"success": false}""")]
    [InlineData(HttpStatusCode.OK, """{"success": true, "result": {}}""")]
    [InlineData(HttpStatusCode.OK, """{"success": true, "result": {"records": [null]}}""")]
    [InlineData(HttpStatusCode.OK, """{"success": true, "result": {"records": [{"mispar_rechev": 11111111}]}}""")]
    [InlineData(HttpStatusCode.OK, """{"success": true, "result": {"records": [{"mispar_rechev": 22940201, "tozeret_nm": {}}]}}""")]
    public async Task Bad_registry_answer_returns_503(HttpStatusCode status, string body)
    {
        _app.Registry.Status = status;
        _app.Registry.Body = body;

        await AssertUnavailable();
    }

    [Fact]
    public async Task Oversized_registry_answer_returns_503()
    {
        _app.Registry.Body = FakeRegistry.Ignis + new string(' ', 64 * 1024);

        await AssertUnavailable();
    }

    [Fact]
    public async Task Network_failure_returns_503()
    {
        _app.Registry.Failure = new HttpRequestException("no network");

        await AssertUnavailable();
    }

    [Fact]
    public async Task Timeout_returns_503()
    {
        _app.Registry.Failure = new TaskCanceledException();

        await AssertUnavailable();
    }

    [Fact]
    public async Task Missing_or_unreasonable_fields_become_null()
    {
        _app.Registry.Body = $$$"""
            {"success": true, "result": {"records": [{"mispar_rechev": 22940201, "tozeret_nm": " ",
            "kinuy_mishari": "{{{new string('x', 101)}}}", "shnat_yitzur": 9999, "tokef_dt": "soon"}]}}
            """;
        var client = await _app.CreateLoggedInClient("mechanic");

        Assert.Equal(
            new Vehicle("22940201", null, null, null, null, null, null, null),
            await client.GetFromJsonAsync<Vehicle>("/api/vehicles/22940201"));
    }

    [Fact]
    public async Task Search_is_always_live_and_only_saving_uses_the_last_result()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        await client.GetAsync("/api/vehicles/22940201");
        await client.GetAsync("/api/vehicles/22940201");
        Assert.Equal(2, _app.Registry.Requests.Count);

        _app.Registry.Failure = new HttpRequestException("no network");
        using var scope = _app.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<VehicleRegistry>();

        Assert.Equal("IGNIS", (await registry.FindForSaveAsync("22940201", default))!.Model);
        Assert.Equal(2, _app.Registry.Requests.Count);
        await Assert.ThrowsAsync<VehicleRegistryUnavailableException>(
            () => registry.FindForSaveAsync("20628202", default));
    }

    [Fact]
    public async Task Searches_are_limited_per_user()
    {
        var mechanic = await _app.CreateLoggedInClient("mechanic");
        var manager = await _app.CreateLoggedInClient("manager");
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await mechanic.GetAsync("/api/vehicles/22940201")).StatusCode);
        }

        await AssertError(
            await mechanic.GetAsync("/api/vehicles/22940201"), HttpStatusCode.TooManyRequests, "יותר מדי חיפושים");
        Assert.Equal(20, _app.Registry.Requests.Count);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/vehicles/22940201")).StatusCode);
    }

    private async Task AssertUnavailable()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        await AssertError(
            await client.GetAsync("/api/vehicles/22940201"), HttpStatusCode.ServiceUnavailable, "לא זמין כרגע");
    }

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string message)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains(message, (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);
    }

    public void Dispose() => _app.Dispose();
}
