using System.Security.Claims;
using GarageService.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GarageService.Auth;

public record LoginRequest(string? UserName, string? Password);

public record UserResponse(int Id, string DisplayName, string Role);

public static class AuthEndpoints
{
    private static readonly PasswordHasher<User> Hasher = new();

    // משתמש שלא קיים נבדק מול hash דמה, כדי שזמן התגובה לא יגלה אילו משתמשים קיימים
    private static readonly User DummyUser = CreateDummyUser();

    public static void MapAuth(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(AuthSetup.LoginRateLimit);
        auth.MapPost("/logout", Logout);
        auth.MapGet("/me", (ClaimsPrincipal user) =>
            new UserResponse(
                int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
                user.FindFirstValue(ClaimTypes.Name)!,
                user.FindFirstValue(ClaimTypes.Role)!));
    }

    private static async Task<IResult> Login(
        LoginRequest request, AppDbContext db, HttpContext context, ILoggerFactory loggerFactory)
    {
        if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrEmpty(request.Password))
        {
            return Results.BadRequest(new ErrorResponse("יש להזין שם משתמש וסיסמה."));
        }

        var logger = loggerFactory.CreateLogger("GarageService.Auth");
        var userName = request.UserName.Trim();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == userName);

        var candidate = user ?? DummyUser;
        var result = Hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, request.Password);

        if (user is null || result == PasswordVerificationResult.Failed)
        {
            // שם המשתמש שהוקלד לא נרשם בלוג, כי לפעמים מקלידים שם סיסמה בטעות
            logger.LogWarning("Login failed, from {Ip}", context.Connection.RemoteIpAddress);
            return Results.Json(new ErrorResponse("שם המשתמש או הסיסמה שגויים."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        await context.SignInAsync(new ClaimsPrincipal(identity));
        logger.LogInformation("User {UserId} logged in", user.Id);
        return Results.Ok(new UserResponse(user.Id, user.DisplayName, user.Role.ToString()));
    }

    private static Task Logout(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return context.SignOutAsync();
    }

    private static User CreateDummyUser()
    {
        var user = new User { UserName = "", DisplayName = "" };
        user.PasswordHash = Hasher.HashPassword(user, Guid.NewGuid().ToString());
        return user;
    }
}
