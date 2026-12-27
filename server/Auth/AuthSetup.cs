using System.Threading.RateLimiting;
using GarageService.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace GarageService.Auth;

public static class AuthSetup
{
    public const string ManagerOnly = "ManagerOnly";
    public const string LoginRateLimit = "login";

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

            options.OnRejected = async (context, _) =>
            {
                var http = context.HttpContext;
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GarageService.Auth")
                    .LogWarning("Login blocked by rate limit, from {Ip}", http.Connection.RemoteIpAddress);
                await WriteError(http, StatusCodes.Status429TooManyRequests,
                    "בוצעו יותר מדי ניסיונות כניסה. יש להמתין דקה ולנסות שוב.");
            };
        });
    }

    private static Task WriteError(HttpContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ErrorResponse(message));
    }
}
