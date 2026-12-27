using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GarageService.Tests;

public sealed class RoutingTests : IDisposable
{
    private const string PageMarker = "react-page";

    // תיקיית wwwroot זמנית, כדי שהבדיקות לא יהיו תלויות ב-build של הלקוח
    private readonly DirectoryInfo _webRoot = Directory.CreateTempSubdirectory("garage-tests-");
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public RoutingTests()
    {
        File.WriteAllText(Path.Combine(_webRoot.FullName, "index.html"), PageMarker);
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                // ב-Development מוגש wwwroot האמיתי, גם אם נקבעה תיקייה אחרת
                .UseEnvironment("Production")
                .UseWebRoot(_webRoot.FullName));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Health_returns_only_ok()
    {
        Assert.Equal("ok", await _client.GetStringAsync("/api/health"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/services")]
    public async Task Client_routes_return_the_react_page(string path)
    {
        Assert.Equal(PageMarker, await _client.GetStringAsync(path));
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/no-such-route")]
    public async Task Unknown_api_route_returns_404_and_not_the_react_page(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(PageMarker, await response.Content.ReadAsStringAsync());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _webRoot.Delete(recursive: true);
    }
}
