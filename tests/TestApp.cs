using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using GarageService.Vehicles;

namespace GarageService.Tests;

// השרת האמיתי עם מסד ותיקיית wwwroot זמניים, כך שהבדיקות לא נוגעות ב-garage.db
public sealed class TestApp : WebApplicationFactory<Program>
{
    public const string PageMarker = "react-page";
    public const string ManagerPassword = "manager-password-for-tests";
    public const string MechanicPassword = "mechanic-password-for-tests";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("garage-tests-");

    public FakeRegistry Registry { get; } = new();
    public string DatabasePath => Path.Combine(_folder.FullName, "test.db");
    public string? SeedManagerPassword { get; init; } = ManagerPassword;
    public bool BehindProxy { get; init; }

    // HTTPS, כי בייצור עוגיית הכניסה נשלחת רק בחיבור מאובטח
    public TestApp() => ClientOptions.BaseAddress = new Uri("https://localhost");

    // לקוח ששולח את הכותרת הנדרשת, כמו הדפדפן שלנו
    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Garage-Client", "web");
        return client;
    }

    public async Task<HttpClient> CreateLoggedInClient(string userName)
    {
        var client = CreateApiClient();
        var password = userName == "מנהל" ? ManagerPassword : MechanicPassword;
        var response = await client.PostAsJsonAsync("/api/auth/login", new { userName, password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "index.html"), PageMarker);

        // ב-Development מוגש wwwroot האמיתי, גם אם נקבעה תיקייה אחרת
        builder.UseEnvironment("Production")
            .UseWebRoot(_folder.FullName)
            .UseSetting("DatabasePath", DatabasePath)
            .UseSetting("BehindProxy", BehindProxy.ToString())
            .UseSetting("SeedPasswords:manager", SeedManagerPassword)
            .UseSetting("SeedPasswords:mechanic", MechanicPassword)
            // אף בדיקה לא פונה למאגר האמיתי. שאר הגדרות הלקוח נשארות כמו בשרת
            .ConfigureTestServices(services => services.AddHttpClient(nameof(VehicleRegistry))
                .ConfigurePrimaryHttpMessageHandler(() => Registry));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _folder.Exists)
        {
            // משחרר את הקובץ, אחרת Windows לא מאפשר למחוק אותו
            SqliteConnection.ClearAllPools();
            _folder.Delete(recursive: true);
            _folder.Refresh();
        }
    }
}
