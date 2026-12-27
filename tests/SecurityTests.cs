using System.Net;
using System.Net.Http.Json;
using GarageService.Data;
using GarageService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GarageService.Tests;

// ניסיונות לעקוף את ההגנות. בדיקות של מסך מסוים נמצאות בקובץ שלו
public sealed class SecurityTests : IDisposable
{
    private readonly TestApp _app = new();

    // נתיב חדש שייפתח בטעות לכולם יפיל את הבדיקה
    [Fact]
    public void Only_these_routes_are_open_without_login()
    {
        var open = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => ((RouteEndpoint)e).RoutePattern.RawText)
            .Order();

        Assert.Equal(
            new[] { "/api/auth/login", "/api/health", "/api/{**path}", "{*path:nonfile}" }.Order(), open);
    }

    [Fact]
    public async Task Deleted_user_loses_access_immediately()
    {
        var client = await _app.CreateLoggedInClient("מכונאי");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/services")).StatusCode);

        // קודם הטיפולים, כי המסד לא מאפשר למחוק משתמש שיש לו טיפולים
        await UseDatabase(async db =>
        {
            await db.ServiceRecords.ExecuteDeleteAsync();
            await db.Users.Where(u => u.UserName == "מכונאי").ExecuteDeleteAsync();
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/services")).StatusCode);
    }

    [Fact]
    public async Task Manager_who_became_a_mechanic_loses_the_dashboard_immediately()
    {
        var client = await _app.CreateLoggedInClient("מנהל");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/dashboard")).StatusCode);

        await UseDatabase(db => db.Users.Where(u => u.UserName == "מנהל")
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Role, UserRole.Mechanic)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Forged_cookie_is_rejected()
    {
        var client = _app.CreateApiClient();
        client.DefaultRequestHeaders.Add("Cookie", "garage-auth=forged-value");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/services")).StatusCode);
    }

    // CSRF: הדפדפן מחובר, אבל הבקשה הגיעה מאתר זר ולכן אין בה את הכותרת
    [Fact]
    public async Task Logged_in_request_without_the_client_header_is_rejected()
    {
        var client = await _app.CreateLoggedInClient("מכונאי");
        client.DefaultRequestHeaders.Remove("X-Garage-Client");

        var response = await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("מנהל' --")]
    public async Task Sql_in_the_user_name_does_not_log_in(string userName)
    {
        var response = await _app.CreateApiClient().PostAsJsonAsync("/api/auth/login", new { userName, password = "x" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("'); DROP TABLE ServiceRecords; --")]
    public async Task Malicious_text_is_kept_as_plain_text(string text)
    {
        var client = await _app.CreateLoggedInClient("מכונאי");
        var signature = await client.GetByteArrayAsync($"/api/services/{await FirstServiceId()}/signature");

        var response = await client.PostAsJsonAsync("/api/services", new SaveServiceRequest(
            Guid.NewGuid(), "22940201", text, text, "data:image/png;base64," + Convert.ToBase64String(signature)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var details = await client.GetAsync(response.Headers.Location);
        Assert.Equal("application/json", details.Content.Headers.ContentType!.MediaType);
        Assert.Equal(text, (await details.Content.ReadFromJsonAsync<ServiceDetails>())!.FaultDescription);
        // כל הטיפולים עדיין קיימים
        Assert.Equal(17, (await client.GetFromJsonAsync<List<ServiceSummary>>("/api/services"))!.Count);
    }

    [Fact]
    public async Task Server_error_does_not_reveal_technical_details()
    {
        var client = await _app.CreateLoggedInClient("מכונאי");
        await UseDatabase(db => db.Database.ExecuteSqlRawAsync("ALTER TABLE ServiceRecords RENAME TO Broken"));

        var response = await client.GetAsync("/api/services");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal(new ErrorResponse("אירעה תקלה בשרת. אפשר לנסות שוב בעוד רגע."), error);
    }

    // בבדיקות המסד נמצא דווקא בתוך wwwroot, וגם אז סוג הקובץ חסום להורדה
    [Theory]
    [InlineData("/test.db")]
    [InlineData("/Data/garage.db")]
    [InlineData("/%2e%2e/Data/garage.db")]
    [InlineData("/appsettings.json")]
    public async Task Database_and_settings_files_cannot_be_downloaded(string path)
    {
        var client = await _app.CreateLoggedInClient("מנהל");

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
    }

    private async Task<Guid> FirstServiceId()
    {
        var id = Guid.Empty;
        await UseDatabase(async db => id = await db.ServiceRecords.Select(r => r.Id).FirstAsync());
        return id;
    }

    private async Task UseDatabase(Func<AppDbContext, Task> action)
    {
        using var scope = _app.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public void Dispose() => _app.Dispose();
}
