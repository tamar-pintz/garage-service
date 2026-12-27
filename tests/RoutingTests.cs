using System.Net;

namespace GarageService.Tests;

public sealed class RoutingTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly HttpClient _client;

    public RoutingTests()
    {
        _client = _app.CreateClient();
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
        Assert.Equal(TestApp.PageMarker, await _client.GetStringAsync(path));
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/no-such-route")]
    public async Task Unknown_api_route_returns_404_and_not_the_react_page(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(TestApp.PageMarker, await response.Content.ReadAsStringAsync());
    }

    public void Dispose() => _app.Dispose();
}
