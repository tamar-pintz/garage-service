using GarageService.Auth;

namespace GarageService.Vehicles;

public static class VehicleEndpoints
{
    public static void AddVehicles(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddHttpClient<VehicleRegistry>(http =>
            {
                http.Timeout = TimeSpan.FromSeconds(8);
                // תשובה רגילה היא כ-2KB
                http.MaxResponseContentBufferSize = 64 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
            });
    }

    public static void MapVehicles(this WebApplication app)
    {
        // plate אופציונלי, כדי שגם מספר ריק יקבל את הודעת הקלט ולא 404
        app.MapGet("/api/vehicles/{plate?}", GetVehicle).RequireRateLimiting(AuthSetup.VehicleRateLimit);
    }

    private static async Task<IResult> GetVehicle(
        string? plate, VehicleRegistry registry, ILogger<VehicleRegistry> logger, CancellationToken cancellationToken)
    {
        var normalized = PlateNumber.Normalize(plate);
        if (normalized is null)
        {
            return Results.BadRequest(new ErrorResponse(PlateNumber.InvalidMessage));
        }

        try
        {
            var vehicle = await registry.FindAsync(normalized, cancellationToken);
            return vehicle is null ? VehicleNotFound() : Results.Ok(vehicle);
        }
        catch (VehicleRegistryUnavailableException e)
        {
            logger.LogWarning(e, "Vehicle lookup failed");
            return RegistryUnavailable();
        }
    }

    // משמשות גם את שמירת הטיפול
    public static IResult VehicleNotFound() => Results.NotFound(new ErrorResponse(
        "הרכב לא נמצא במאגר. המאגר כולל רכב פרטי פעיל משנת 1996 ורכב מסחרי עד 3.5 טון משנת 1998."));

    public static IResult RegistryUnavailable() => Results.Json(
        new ErrorResponse("מאגר משרד התחבורה לא זמין כרגע. אפשר לנסות שוב בעוד רגע."),
        statusCode: StatusCodes.Status503ServiceUnavailable);
}
