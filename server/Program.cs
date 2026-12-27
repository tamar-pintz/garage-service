using GarageService.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDatabase();

var app = builder.Build();

app.PrepareDatabase();

// קובצי React אחרי build נמצאים ב-wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Text("ok"));

// נתיב API שלא קיים מחזיר 404. כל נתיב אחר מחזיר את דף React, והניתוב נעשה בלקוח
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

// חושף את Program לפרויקט הבדיקות
public partial class Program;
