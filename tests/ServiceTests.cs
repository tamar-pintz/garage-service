using System.Net;
using System.Net.Http.Json;
using GarageService.Data;
using GarageService.Services;
using GarageService.Vehicles;
using Microsoft.Extensions.DependencyInjection;

namespace GarageService.Tests;

public sealed class ServiceTests : IDisposable
{
    private const string PngPrefix = "data:image/png;base64,";

    // תמונת PNG אמיתית של פיקסל אחד
    private const string Pixel =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    private readonly TestApp _app = new();

    [Fact]
    public async Task Service_and_signature_are_saved_together_and_can_be_viewed()
    {
        var mechanic = await _app.CreateLoggedInClient("mechanic");
        var before = DateTime.UtcNow;

        var response = await Save(mechanic, plate: "229-40-201", fault: "  רעש בבלימה  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = await ReadId(response);
        // גם משתמש אחר רואה את הטיפול
        var manager = await _app.CreateLoggedInClient("manager");
        var details = await manager.GetFromJsonAsync<ServiceDetails>($"/api/services/{id}");
        Assert.Equal(
            new Vehicle("22940201", "סוזוקי יפן", "IGNIS", "GLX", 2018, "זהב מטאלי", "בנזין", new DateOnly(2027, 12, 31)),
            details!.Vehicle);
        Assert.Equal("רעש בבלימה", details.FaultDescription);
        Assert.Equal("עובד המוסך", details.CreatedBy);
        Assert.Equal(DateTimeKind.Utc, details.CreatedAtUtc.Kind);
        Assert.InRange(details.CreatedAtUtc, before, DateTime.UtcNow);

        var signature = await manager.GetAsync($"/api/services/{id}/signature");
        Assert.Equal("image/png", signature.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Convert.FromBase64String(Pixel), await signature.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Vehicle_details_creator_and_date_from_the_client_are_ignored()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        var response = await client.PostAsJsonAsync("/api/services", new
        {
            clientRequestId = Guid.NewGuid(),
            plate = "22940201",
            faultDescription = "תקלה",
            treatmentDescription = "טיפול",
            signature = PngPrefix + Pixel,
            manufacturer = "FAKE",
            model = "FAKE",
            vehicle = new { model = "FAKE" },
            createdByUserId = 1,
            createdBy = "FAKE",
            createdAtUtc = "2001-01-01T00:00:00Z",
        });

        var body = await client.GetStringAsync($"/api/services/{await ReadId(response)}");
        Assert.DoesNotContain("FAKE", body);
        Assert.DoesNotContain("2001", body);
        Assert.Contains("IGNIS", body);
    }

    [Theory]
    [InlineData("123", "תקלה", "טיפול", "7 או 8 ספרות")]
    [InlineData("22940201", "  א ", "טיפול", "לתאר את התקלה")]
    [InlineData("22940201", null, "טיפול", "לתאר את התקלה")]
    [InlineData("22940201", "תקלה", "", "לתאר את הטיפול")]
    public async Task Invalid_fields_return_400(string plate, string? fault, string? treatment, string message)
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await Save(client, plate: plate, fault: fault, treatment: treatment),
            HttpStatusCode.BadRequest, message);
        AssertNothingWasSaved();
        Assert.Empty(_app.Registry.Requests);
    }

    [Fact]
    public async Task Text_length_is_limited_to_2000()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await Save(client, fault: new string('א', 2001)), HttpStatusCode.BadRequest, "התקלה");
        Assert.Equal(HttpStatusCode.Created, (await Save(client, fault: new string('א', 2000))).StatusCode);
    }

    [Fact]
    public async Task Missing_request_id_returns_400()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await Save(client, requestId: Guid.Empty), HttpStatusCode.BadRequest, "אינה תקינה");
    }

    public static TheoryData<string?> BadSignatures()
    {
        var png = Convert.FromBase64String(Pixel);

        var tooWide = png.ToArray();
        tooWide[18] = 0x40;

        var noWidth = png.ToArray();
        noWidth[19] = 0;

        // התחלה וסוף תקינים, אבל מעל 200KB
        var tooLarge = png[..^12].Concat(new byte[200 * 1024]).Concat(png[^12..]).ToArray();

        return new TheoryData<string?>
        {
            null,
            "",
            PngPrefix,
            PngPrefix + "not base64!",
            PngPrefix + Convert.ToBase64String("<script>alert(1)</script>"u8.ToArray()),
            "data:image/svg+xml;base64," + Pixel,
            PngPrefix + Convert.ToBase64String(png[..20]),
            PngPrefix + Convert.ToBase64String(png[..^5]),
            PngPrefix + Convert.ToBase64String(tooWide),
            PngPrefix + Convert.ToBase64String(noWidth),
            PngPrefix + Convert.ToBase64String(tooLarge),
        };
    }

    [Theory]
    [MemberData(nameof(BadSignatures))]
    public async Task Signature_that_is_not_a_reasonable_png_returns_400(string? signature)
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await Save(client, signature: signature), HttpStatusCode.BadRequest, "החתימה");
        AssertNothingWasSaved();
    }

    [Fact]
    public async Task Saving_the_same_form_again_returns_the_first_record()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        var requestId = Guid.NewGuid();
        var first = await Save(client, requestId);
        // ניסיון חוזר מצליח גם כשהמאגר נפל בינתיים
        _app.Registry.Failure = new HttpRequestException("no network");

        var second = await Save(client, requestId);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await ReadId(first), await ReadId(second));
        Assert.Equal(9, CountRecords());
    }

    [Fact]
    public async Task Simultaneous_saves_of_the_same_form_create_one_record()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        var requestId = Guid.NewGuid();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Save(client, requestId)));

        Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode));
        Assert.Single((await Task.WhenAll(responses.Select(ReadId))).Distinct());
        Assert.Equal(9, CountRecords());
    }

    [Fact]
    public async Task Changed_form_with_the_same_request_id_is_not_reported_as_saved()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        var requestId = Guid.NewGuid();
        var id = await ReadId(await Save(client, requestId, fault: "מקורי"));

        await AssertError(await Save(client, requestId, fault: "שונה"), HttpStatusCode.Conflict, "כבר נשמר");

        Assert.Equal("מקורי", (await client.GetFromJsonAsync<ServiceDetails>($"/api/services/{id}"))!.FaultDescription);
    }

    [Fact]
    public async Task Registry_failure_after_the_search_does_not_fail_the_save()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        await client.GetAsync("/api/vehicles/22940201");
        _app.Registry.Failure = new HttpRequestException("no network");

        Assert.Equal(HttpStatusCode.Created, (await Save(client)).StatusCode);
        await AssertError(await Save(client, plate: "20628202"), HttpStatusCode.ServiceUnavailable, "לא זמין כרגע");
    }

    [Fact]
    public async Task Unknown_vehicle_is_not_saved()
    {
        _app.Registry.Body = """{"success": true, "result": {"records": []}}""";
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await Save(client), HttpStatusCode.NotFound, "לא נמצא במאגר");
        AssertNothingWasSaved();
    }

    [Fact]
    public async Task Saves_are_limited_per_user()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await Save(client)).StatusCode);
        }

        await AssertError(await Save(client), HttpStatusCode.TooManyRequests, "ניסיונות שמירה");
    }

    [Fact]
    public async Task List_is_sorted_from_new_to_old_without_signatures()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        var services = await Search(client, "");

        Assert.Equal(8, services.Count);
        Assert.Equal(services.OrderByDescending(s => s.CreatedAtUtc), services);
        Assert.All(services, s => Assert.Equal(DateTimeKind.Utc, s.CreatedAtUtc.Kind));
        Assert.DoesNotContain("signature", await client.GetStringAsync("/api/services"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Search_finds_by_plate_model_or_text()
    {
        var client = await _app.CreateLoggedInClient("mechanic");
        await Save(client, fault: "100% מילה-ייחודית", treatment: "החלפת FILTER");

        Assert.All(await Search(client, "206-28-202"), s => Assert.Equal("20628202", s.Plate));
        Assert.Equal(2, (await Search(client, "206-28-202")).Count);
        Assert.Equal(3, (await Search(client, " ignis ")).Count);
        Assert.Single(await Search(client, "מילה-ייחודית"));
        Assert.Single(await Search(client, "filter"));
        // תווים מיוחדים הם טקסט רגיל
        Assert.Single(await Search(client, "%"));
        Assert.Empty(await Search(client, "' OR 1=1 --"));
        Assert.Empty(await Search(client, "---"));
    }

    [Fact]
    public async Task Too_long_search_returns_400()
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await client.GetAsync("/api/services?search=" + new string('x', 101)),
            HttpStatusCode.BadRequest, "ארוך מדי");
    }

    [Theory]
    [InlineData("")]
    [InlineData("/signature")]
    public async Task Unknown_service_returns_404(string suffix)
    {
        var client = await _app.CreateLoggedInClient("mechanic");

        await AssertError(await client.GetAsync($"/api/services/{Guid.NewGuid()}{suffix}"),
            HttpStatusCode.NotFound, "הטיפול לא נמצא");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Signed_service_cannot_be_changed_or_deleted(string method)
    {
        var client = await _app.CreateLoggedInClient("manager");
        var id = (await Search(client, ""))[0].Id;

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), $"/api/services/{id}"));

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(8, CountRecords());
    }

    private static Task<HttpResponseMessage> Save(
        HttpClient client, Guid? requestId = null, string plate = "22940201",
        string? fault = "תקלה", string? treatment = "טיפול", string? signature = PngPrefix + Pixel) =>
        client.PostAsJsonAsync("/api/services", new SaveServiceRequest(
            requestId ?? Guid.NewGuid(), plate, fault, treatment, signature));

    private static async Task<Guid> ReadId(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<SavedService>())!.Id;

    private static async Task<List<ServiceSummary>> Search(HttpClient client, string text) =>
        (await client.GetFromJsonAsync<List<ServiceSummary>>("/api/services?search=" + Uri.EscapeDataString(text)))!;

    private int CountRecords()
    {
        using var scope = _app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceRecords.Count();
    }

    // שמונת טיפולי הדוגמה בלבד
    private void AssertNothingWasSaved() => Assert.Equal(8, CountRecords());

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string message)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains(message, (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);
    }

    public void Dispose() => _app.Dispose();
}
