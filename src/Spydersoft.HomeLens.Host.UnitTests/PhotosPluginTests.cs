using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Spydersoft.HomeLens.Plugin.Photos;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class PhotosPluginTests
{
    private sealed class Nas : HttpMessageHandler
    {
        public List<string> Addresses { get; } = [];
        public List<string> Sessions { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Addresses.Add(request.RequestUri!.ToString());
            var form = await request.Content!.ReadAsStringAsync(token);
            if (request.Headers.TryGetValues("Cookie", out var cookies))
                Sessions.Add($"{cookies.Single()} {request.Headers.GetValues("X-SYNO-TOKEN").Single()}");
            if (form.Contains("SYNO.Foto.Thumbnail"))
            {
                var image = new ByteArrayContent([1, 2]);
                image.Headers.ContentType = new("image/jpeg");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = image };
            }

            var data = form.Contains("SYNO.API.Auth") ? """{"sid":"s","synotoken":"t"}"""
                : form.Contains("GeneralTag") ? """{"list":[{"id":3,"name":"Frame"}]}"""
                : """{"list":[{"id":9,"time":1700000000,"additional":{"thumbnail":{"cache_key":"9_1","unit_id":10}}}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{"success":true,"data":{{data}}}""", Encoding.UTF8, "application/json")
            };
        }
    }

    [Test]
    public async Task Serves_only_the_photos_it_chose()
    {
        var nas = new Nas();
        var settings = new PhotosSettings { Connection = "n", Tags = ["frame"] };
        var connection = new PluginConnection("n", SynologyConnection.Type, "NAS",
            new Dictionary<string, string> { ["url"] = "http://nas", ["account"] = "a", ["password"] = "test-only" });
        var context = new PluginContext(NullLogger.Instance, TimeProvider.System, new HttpClient(nas), settings)
        {
            Connections = new Dictionary<string, PluginConnection> { ["n"] = connection }
        };
        var plugin = new PhotosPlugin();

        var data = (PhotosData)(await plugin.FetchAsync(context, CancellationToken.None))!;
        var file = await plugin.FileAsync(context, data.Photos.Single().Key, CancellationToken.None);
        var other = await plugin.FileAsync(context, "0-999", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(file!.ContentType, Is.EqualTo("image/jpeg"));
            Assert.That(other, Is.Null);
            Assert.That(nas.Sessions, Is.Not.Empty.And.All.EqualTo("id=s t"));
            Assert.That(nas.Addresses, Has.None.Contains("test-only"));
        });
    }
}
