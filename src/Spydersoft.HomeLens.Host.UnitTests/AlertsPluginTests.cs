using System.Net;
using Spydersoft.HomeLens.Plugin.Alerts;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class AlertsPluginTests
{
    private static RawAlert Raw(string name, string state, string severity = "warning") => new(
        new() { ["alertname"] = name, ["severity"] = severity }, null, state, null);

    [Test]
    public void Keeps_what_is_firing_or_pending_and_puts_the_worst_first()
    {
        var alerts = AlertsPlugin.Read("test",
        [
            Raw("Soon", "pending", "critical"), Raw("Watchdog", "firing"), Raw("Disk", "Alerting"),
            Raw("Fine", "Normal (NoData)"), Raw("Down", "firing", "critical")
        ], new AlertsSettings());

        Assert.That(AlertsPlugin.Order(alerts).Select(a => a.Name), Is.EqualTo(new[] { "Down", "Disk", "Soon" }));
    }

    [Test]
    public void Says_why_a_source_failed()
    {
        var refused = new HttpRequestException("https://secret.example", null, HttpStatusCode.Unauthorized);

        Assert.Multiple(() =>
        {
            Assert.That(AlertsPlugin.Reason(refused), Is.EqualTo("401 Unauthorized"));
            Assert.That(AlertsPlugin.Reason(new HttpRequestException("https://secret.example")), Is.EqualTo("could not connect"));
            Assert.That(AlertsPlugin.Reason(new TaskCanceledException()), Is.EqualTo("timed out"));
        });
    }

    [TestCase("noisy", "none")]
    [TestCase("other", "major")]
    public void Ignored_components_do_not_count_against_a_status_page(string ignored, string indicator)
    {
        var component = new StatusComponent("1", "noisy", "partial_outage");
        var summary = new StatusSummary(null, new StatusIndicator("major"), [component],
            [new StatusIncident("Outage", [component])]);

        Assert.That(AlertsPlugin.Status("page", summary, [ignored]).Indicator, Is.EqualTo(indicator));
    }
}
