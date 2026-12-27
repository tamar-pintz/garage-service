using GarageService.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GarageService.Tests;

public sealed class DatabaseTests : IDisposable
{
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly TestApp _app = new();

    [Fact]
    public void New_database_contains_the_sample_data()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var records = db.ServiceRecords.Include(r => r.CreatedByUser).OrderBy(r => r.CreatedAtUtc).ToList();

        Assert.Equal(2, db.Users.Count());
        Assert.Equal(8, records.Count);
        Assert.Equal(6, records.Select(r => r.Plate).Distinct().Count());
        Assert.All(records, r => Assert.Equal(PngHeader, r.SignaturePng.Take(8)));

        var first = records[0];
        Assert.Equal("22940201", first.Plate);
        Assert.Equal("manager", first.CreatedByUser!.UserName);
        Assert.Equal(new DateTime(2026, 12, 1, 6, 40, 0), first.CreatedAtUtc);
        Assert.Equal(DateTimeKind.Utc, first.CreatedAtUtc.Kind);
    }

    [Fact]
    public void Passwords_are_stored_only_as_hashes()
    {
        using var scope = _app.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Single(u => u.UserName == "manager");

        Assert.DoesNotContain(TestApp.ManagerPassword, manager.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(manager, manager.PasswordHash, TestApp.ManagerPassword));
    }

    [Fact]
    public void All_data_is_in_the_main_file_and_not_in_a_wal_file()
    {
        using var client = _app.CreateClient();

        Assert.True(File.Exists(_app.DatabasePath));
        Assert.False(File.Exists(_app.DatabasePath + "-wal"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("too-short")]
    public void Creating_a_database_without_a_proper_password_stops_with_a_clear_message(string? password)
    {
        using var app = new TestApp { SeedManagerPassword = password };

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());

        Assert.Contains("SeedPasswords:manager", error.Message);
    }

    public void Dispose() => _app.Dispose();
}
