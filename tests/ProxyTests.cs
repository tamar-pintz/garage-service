using System.Net;
using System.Net.Http.Json;

namespace GarageService.Tests;

// הכותרות שמגיעות מהפרוקסי של Render
public sealed class ProxyTests
{
    [Fact]
    public async Task Login_attempts_are_limited_by_the_real_address_behind_the_proxy()
    {
        using var app = new TestApp { BehindProxy = true };
        var client = app.CreateApiClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await FailLogin(client, "203.0.113.1", $"198.51.100.{i}"));
        }

        // X-Forwarded-For מזויף לא עוקף את החסימה, ומשתמש מכתובת אחרת לא נחסם
        Assert.Equal(HttpStatusCode.TooManyRequests, await FailLogin(client, "203.0.113.1", "198.51.100.9"));
        Assert.Equal(HttpStatusCode.Unauthorized, await FailLogin(client, "203.0.113.2", "198.51.100.9"));
    }

    [Fact]
    public async Task Without_a_proxy_forged_addresses_do_not_bypass_the_login_limit()
    {
        using var app = new TestApp();
        var client = app.CreateApiClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await FailLogin(client, $"203.0.113.{i}", $"198.51.100.{i}"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await FailLogin(client, "203.0.113.9", "198.51.100.9"));
    }

    // הדפדפן מקבל HSTS רק כשהשרת יודע שהבקשה המקורית הייתה ב-HTTPS
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Original_https_is_recognized_only_behind_the_proxy(bool behindProxy)
    {
        using var app = new TestApp { BehindProxy = behindProxy };
        var client = app.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "http://garage.example/api/health");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(behindProxy, response.Headers.Contains("Strict-Transport-Security"));
    }

    private static async Task<HttpStatusCode> FailLogin(HttpClient client, string cloudflareIp, string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { userName = "מנהל", password = "wrong" }),
        };
        request.Headers.Add("CF-Connecting-IP", cloudflareIp);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return (await client.SendAsync(request)).StatusCode;
    }
}
