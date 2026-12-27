using System.Security.Claims;
using System.Threading.RateLimiting;
using GarageService.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace GarageService.Auth;

public static class AuthSetup
{
    public const string ManagerOnly = "ManagerOnly";
    public const string LoginRateLimit = "login";
    public const string VehicleRateLimit = "vehicle";
    public const string SaveRateLimit = "save";

    public static void AddAuth(this IServiceCollection services, IWebHostEnvironment environment)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "garage-auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            // בפיתוח השרת רץ ב-HTTP מקומי
            options.Cookie.SecurePolicy = environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
            options.SlidingExpiration = true;
            // ברירת המחדל מחדשת רק אחרי חצי מהזמן, ואז משתמש פעיל עלול להתנתק אחרי חצי שעה של הפסקה
            options.Events.OnCheckSlidingExpiration = context =>
            {
                context.ShouldRenew = context.ElapsedTime > TimeSpan.FromMinutes(1);
                return Task.CompletedTask;
            };

            options.Events.OnValidatePrincipal = RejectIfUserChanged;

            // ברירת המחדל היא הפניה לדף כניסה. ב-API מחזירים קוד שגיאה
            options.Events.OnRedirectToLogin = context =>
                WriteError(context.HttpContext, StatusCodes.Status401Unauthorized, "יש להתחבר כדי להמשיך.");
            options.Events.OnRedirectToAccessDenied = context =>
                WriteError(context.HttpContext, StatusCodes.Status403Forbidden, "אין לך הרשאה לפעולה הזו.");
        });

        services.AddAuthorizationBuilder()
            // כל נתיב דורש כניסה, אלא אם סומן במפורש AllowAnonymous
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(ManagerOnly, policy => policy.RequireRole(nameof(UserRole.Manager)));

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));

            // לפי משתמש, כדי שהשרת לא ישמש לסריקת מאגר הרכב
            options.AddPolicy(VehicleRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));

            // גם שמירה עלולה לפנות למאגר. המכסה נפרדת, כדי שחיפושים לא יחסמו שמירה
            options.AddPolicy(SaveRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));

            options.OnRejected = async (context, _) =>
            {
                var http = context.HttpContext;
                var policy = http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GarageService.Auth")
                    .LogWarning("Blocked by rate limit {Policy}, from {Ip}, user {UserId}", policy,
                        http.Connection.RemoteIpAddress, http.User.FindFirstValue(ClaimTypes.NameIdentifier));
                await WriteError(http, StatusCodes.Status429TooManyRequests, policy switch
                {
                    VehicleRateLimit => "בוצעו יותר מדי חיפושים. יש להמתין דקה ולנסות שוב.",
                    SaveRateLimit => "בוצעו יותר מדי ניסיונות שמירה. יש להמתין דקה ולנסות שוב.",
                    _ => "בוצעו יותר מדי ניסיונות כניסה. יש להמתין דקה ולנסות שוב.",
                });
            };
        });
    }

    // העוגייה זוכרת את המשתמש כפי שהיה בזמן הכניסה. משתמש שנמחק או שתפקידו השתנה נחסם מיד, ולא רק כשתפוג
    private static async Task RejectIfUserChanged(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var id = int.Parse(context.Principal!.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id);

        if (user is null || !context.Principal!.IsInRole(user.Role.ToString()))
        {
            context.RejectPrincipal();
        }
    }

    private static Task WriteError(HttpContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ErrorResponse(message));
    }
}
