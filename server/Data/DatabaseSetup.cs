using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GarageService.Data;

public static class DatabaseSetup
{
    private const int MinPasswordLength = 4;

    public static void AddDatabase(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            // הנתיב יחסי לתיקיית השרת, ולא לתיקיית ה-bin. הבדיקות קובעות נתיב מלא לקובץ זמני
            var root = provider.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
            var path = provider.GetRequiredService<IConfiguration>()["DatabasePath"] ?? "Data/garage.db";
            options.UseSqlite($"Data Source={Path.Combine(root, path)}");
        });
    }

    // יוצר או מעדכן את הטבלאות, וטוען נתוני דוגמה רק כשהמסד ריק
    public static void PrepareDatabase(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.Database.Migrate();

        if (!db.Users.Any())
        {
            var seedPath = Path.Combine(app.Environment.ContentRootPath, "../seed/seed-data.json");
            AddSampleData(db, app.Configuration, seedPath);
        }

        // EF יוצר מסד במצב WAL, ואז חלק מהנתונים עלול להישאר בקובץ צדדי שלא נכנס ל-Git
        db.Database.ExecuteSqlRaw("PRAGMA journal_mode=DELETE;");
    }

    private static void AddSampleData(AppDbContext db, IConfiguration configuration, string seedPath)
    {
        // המפתחות באנגלית משמשים בקובץ הדוגמה ובהגדרת הסיסמאות. שמות הכניסה בעברית
        var users = new Dictionary<string, User>
        {
            ["manager"] = new() { UserName = "מנהל", DisplayName = "מנהל המוסך", Role = UserRole.Manager },
            ["mechanic"] = new() { UserName = "מכונאי", DisplayName = "עובד המוסך", Role = UserRole.Mechanic },
        };

        var hasher = new PasswordHasher<User>();
        foreach (var (key, user) in users)
        {
            user.PasswordHash = hasher.HashPassword(user, ReadPassword(configuration, key));
        }

        var seed = JsonSerializer.Deserialize<SeedFile>(File.ReadAllText(seedPath), new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("The seed file is empty.");

        db.Users.AddRange(users.Values);
        db.ServiceRecords.AddRange(seed.Services.Select(service =>
        {
            var vehicle = seed.Vehicles[service.Vehicle];
            return new ServiceRecord
            {
                Id = Guid.NewGuid(),
                ClientRequestId = Guid.NewGuid(),
                Plate = vehicle.Plate,
                Manufacturer = vehicle.Manufacturer,
                Model = vehicle.Model,
                Trim = vehicle.Trim,
                Year = vehicle.Year,
                Color = vehicle.Color,
                Fuel = vehicle.Fuel,
                TestValidUntil = vehicle.TestValidUntil,
                FaultDescription = service.Fault,
                TreatmentDescription = service.Treatment,
                SignaturePng = Convert.FromBase64String(seed.SignaturesPngBase64[service.Signature]),
                CreatedAtUtc = service.CreatedAtUtc,
                CreatedByUser = users[service.CreatedBy],
            };
        }));

        // שמירה אחת: או שהכול נטען, או ששום דבר לא נטען
        db.SaveChanges();
    }

    // הודעת השגיאה באנגלית, כי עברית לא מוצגת נכון בכל חלון פקודה
    private static string ReadPassword(IConfiguration configuration, string userKey)
    {
        var key = $"SeedPasswords:{userKey}";
        var password = configuration[key];
        if (password is null || password.Length < MinPasswordLength)
        {
            throw new InvalidOperationException(
                $"Cannot create a new database: '{key}' is missing or shorter than {MinPasswordLength} characters. " +
                $"In the server folder run: dotnet user-secrets set \"{key}\" \"<password>\"");
        }

        return password;
    }

    private record SeedFile(
        Dictionary<string, SeedVehicle> Vehicles,
        List<SeedService> Services,
        List<string> SignaturesPngBase64);

    private record SeedVehicle(
        string Plate, string Manufacturer, string Model, string Trim,
        int Year, string Color, string Fuel, DateOnly TestValidUntil);

    private record SeedService(
        string Vehicle, DateTime CreatedAtUtc, string CreatedBy,
        string Fault, string Treatment, int Signature);
}
