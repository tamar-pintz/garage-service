using Microsoft.AspNetCore.HttpOverrides;

namespace GarageService.Auth;

public static class RequestProtection
{
    private const string ClientHeader = "X-Garage-Client";

    private const string ContentSecurityPolicy =
        "default-src 'self'; img-src 'self' data: blob:; object-src 'none'; " +
        "base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    // ב-Render הבקשות מגיעות דרך Cloudflare ופרוקסי, ב-HTTP. כאן משחזרים את כתובת המשתמש ואת ה-HTTPS המקורי.
    // מופעל רק שם: בלי פרוקסי, כל אחד יכול לזייף את הכותרות ולעקוף את הגבלת ניסיונות הכניסה
    public static void UseProxyHeaders(this WebApplication app)
    {
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            // Cloudflare קובע את הכותרת הזו בעצמו. ב-X-Forwarded-For עלול להישאר ערך שהמשתמש שלח
            ForwardedForHeaderName = "CF-Connecting-IP",
        };
        // כתובות הפרוקסי של Render אינן קבועות, ולכן אין רשימה לבדוק מולה
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
        app.UseForwardedHeaders(options);
    }

    public static void UseSecurityHeaders(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            // OnStarting, כי טיפול בשגיאה מוחק כותרות שנקבעו קודם
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "no-referrer";
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    headers.CacheControl = "no-store";
                }

                return Task.CompletedTask;
            });
            return next(context);
        });
    }

    // הגנה מ-CSRF: טופס באתר זר לא יכול להוסיף כותרת משלו לבקשה
    public static void UseClientHeaderCheck(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            var method = context.Request.Method;
            var isReadOnly = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);
            if (isReadOnly || context.Request.Headers.ContainsKey(ClientHeader))
            {
                return next(context);
            }

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return context.Response.WriteAsJsonAsync(new ErrorResponse("הבקשה נדחתה. יש לרענן את הדף ולנסות שוב."));
        });
    }
}
