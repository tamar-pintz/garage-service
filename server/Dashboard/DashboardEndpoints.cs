using GarageService.Auth;

namespace GarageService.Dashboard;

public static class DashboardEndpoints
{
    public static void MapDashboard(this WebApplication app)
    {
        // המדדים עוד לא מומשו. ההרשאה כבר נאכפת
        app.MapGet("/api/dashboard", () => Results.NoContent()).RequireAuthorization(AuthSetup.ManagerOnly);
    }
}
