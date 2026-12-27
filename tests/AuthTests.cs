using System.Net;
using System.Net.Http.Json;
using GarageService.Auth;

namespace GarageService.Tests;

public sealed class AuthTests : IDisposable
{
    private readonly TestApp _app = new();

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/auth/logout")]
    [InlineData("GET", "/api/dashboard")]
    [InlineData("GET", "/api/vehicles/22940201")]
    [InlineData("POST", "/api/services")]
    [InlineData("GET", "/api/services")]
    [InlineData("GET", "/api/services/7d3f0c52-1111-4222-8333-944445555666")]
    [InlineData("GET", "/api/services/7d3f0c52-1111-4222-8333-944445555666/signature")]
    public async Task Protected_routes_return_401_without_login(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST") request.Content = JsonContent.Create(new { });

        var response = await _app.CreateApiClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("manager", "Manager", HttpStatusCode.NoContent)]
    [InlineData("mechanic", "Mechanic", HttpStatusCode.Forbidden)]
    public async Task Only_a_manager_can_reach_the_dashboard(string userName, string role, HttpStatusCode expected)
    {
        var client = await _app.CreateLoggedInClient(userName);

        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me");
        Assert.Equal(role, me!.Role);
        Assert.Equal(expected, (await client.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await _app.CreateLoggedInClient("manager");

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Login_cookie_is_protected()
    {
        var response = await Login(_app.CreateApiClient(), "manager", TestApp.ManagerPassword);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task Unknown_user_and_wrong_password_get_the_same_answer()
    {
        var client = _app.CreateApiClient();

        var unknownUser = await Login(client, "nobody", "wrong");
        var wrongPassword = await Login(client, "manager", "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(await unknownUser.Content.ReadAsStringAsync(), await wrongPassword.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    public async Task Invalid_login_request_returns_400(string body)
    {
        var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        var response = await _app.CreateApiClient().PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sixth_login_attempt_in_a_minute_is_blocked_even_with_the_right_password()
    {
        var client = _app.CreateApiClient();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "manager", "wrong")).StatusCode);
        }

        var response = await Login(client, "manager", TestApp.ManagerPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("יש להמתין דקה", error!.Message);
    }

    [Fact]
    public async Task Changing_request_without_the_client_header_is_rejected()
    {
        // CreateClient, ולא CreateApiClient: בלי הכותרת
        var response = await Login(_app.CreateClient(), "manager", TestApp.ManagerPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/api/auth/me")]
    public async Task Every_response_has_security_headers(string path)
    {
        var response = await _app.CreateClient().GetAsync(path);

        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal(path.StartsWith("/api"), response.Headers.CacheControl?.NoStore == true);
    }

    private static Task<HttpResponseMessage> Login(HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { userName, password });

    public void Dispose() => _app.Dispose();
}
