using System.Net;
using Microsoft.AspNetCore.Http;

namespace InvoiceFlow.ApiTests;

public sealed class ApiConfigurationTests
{
    [Fact]
    public async Task DevelopmentDoesNotAddHstsHeader()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory("Development");
        using var client = factory.CreateClient(new()
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/api/customers?pageNumber=1&pageSize=20");

        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task ProductionAddsHstsHeaderOverHttps()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory("Production");
        var response = await factory.Server.SendAsync(context =>
        {
            context.Request.Scheme = "https";
            context.Request.Host = new HostString("invoiceflow.test");
            context.Request.Method = HttpMethods.Get;
            context.Request.Path = "/api/customers";
        });

        Assert.True(response.Response.Headers.TryGetValue("Strict-Transport-Security", out var values));
        Assert.Contains("max-age=31536000", values.ToString());
    }

    [Fact]
    public async Task AllowedDevelopmentOriginReceivesCorsHeader()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/customers");
        request.Headers.Add("Origin", "http://localhost:3000");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Contains("http://localhost:3000", origins);
    }

    [Fact]
    public async Task DisallowedOriginDoesNotReceiveCorsHeader()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/customers");
        request.Headers.Add("Origin", "https://not-allowed.example.com");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task HealthEndpointReturnsSafeHealthyResponse()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
        Assert.DoesNotContain("Server=", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Database=", body, StringComparison.OrdinalIgnoreCase);
    }
}
