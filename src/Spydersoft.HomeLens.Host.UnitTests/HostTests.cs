using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class HostTests
{
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void SetUp()
    {
        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [TestCase("/livez")]
    [TestCase("/readyz")]
    [TestCase("/api/v1/info")]
    [TestCase("/api/openapi/v1.json")]
    public async Task Endpoint_responds_ok(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task The_scheme_a_proxy_reports_is_used()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/openapi/v1.json");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var document = await (await _client.SendAsync(request)).Content.ReadAsStringAsync();

        Assert.That(document, Does.Contain("https://localhost"));
    }

    [Test]
    public async Task Unknown_api_path_is_not_found()
    {
        var response = await _client.GetAsync("/api/v1/nope");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
