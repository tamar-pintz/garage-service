using GarageService;
using GarageService.Auth;
using GarageService.Dashboard;
using GarageService.Data;
using GarageService.Services;
using GarageService.Vehicles;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 512 * 1024;
});

builder.Services.AddDatabase();
builder.Services.AddAuth(builder.Environment);
builder.Services.AddVehicles();

// בפיתוח בקשה לא תקינה זורקת חריגה. כאן היא מחזירה 400 בכל סביבה
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

app.PrepareDatabase();

// הסדר חשוב: כל שלב מגן על אלה שאחריו
if (app.Configuration.GetValue<bool>("BehindProxy"))
{
    app.UseProxyHeaders();
}

app.UseSecurityHeaders();

// הפירוט נכתב בלוג, והמשתמש מקבל הודעה כללית בלבד
app.UseExceptionHandler(errorApp => errorApp.Run(context =>
    context.Response.WriteAsJsonAsync(new ErrorResponse("אירעה תקלה בשרת. אפשר לנסות שוב בעוד רגע."))));

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// קובצי React אחרי build נמצאים ב-wwwroot, ופתוחים גם לפני הכניסה
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseClientHeaderCheck();
app.UseAuthentication();
app.UseAuthorization();
// אחרי זיהוי המשתמש, כי חיפושי רכב מוגבלים לפי משתמש
app.UseRateLimiter();

app.MapGet("/api/health", () => Results.Text("ok")).AllowAnonymous();
app.MapAuth();
app.MapVehicles();
app.MapServices();
app.MapDashboard();

// נתיב API שלא קיים מחזיר 404. כל נתיב אחר מחזיר את דף React, והניתוב נעשה בלקוח
app.MapFallback("/api/{**path}", () => Results.NotFound(new ErrorResponse("הכתובת לא נמצאה."))).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();

// חושף את Program לפרויקט הבדיקות
public partial class Program;
