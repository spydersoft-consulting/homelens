using Spydersoft.HomeLens.Plugin.Calendar;
using Spydersoft.HomeLens.Plugin.Weather;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class BuiltInPluginTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static string Ics(params string[] events) => string.Join("\r\n",
        ["BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:test", .. events, "END:VCALENDAR", ""]);

    private static string Event(string title, string when) =>
        string.Join("\r\n", "BEGIN:VEVENT", $"UID:{title}", "DTSTAMP:20260101T000000Z", $"SUMMARY:{title}", when, "END:VEVENT");

    [Test]
    public void Calendar_lists_upcoming_events_in_order()
    {
        var ics = Ics(
            Event("Past", "DTSTART:20260309T090000Z"),
            Event("Weekly", "DTSTART:20260303T150000Z\r\nRRULE:FREQ=WEEKLY;COUNT=3"),
            Event("Today all day", "DTSTART;VALUE=DATE:20260310"),
            Event("Hidden", "DTSTART:20260311T090000Z"),
            Event("Far off", "DTSTART:20260601T090000Z"));
        var settings = new CalendarSettings { ExcludeTitles = ["hidden"] };

        var events = CalendarPlugin.Upcoming([(new CalendarSource { Name = "Home" }, ics)], settings, Now).Events;

        Assert.Multiple(() =>
        {
            Assert.That(events.Select(e => e.Title), Is.EqualTo(new[] { "Today all day", "Weekly", "Weekly" }));
            Assert.That(events[0].Start, Is.EqualTo("2026-03-10"));
            Assert.That(events[0].AllDay, Is.True);
            Assert.That(events[1].Start, Does.StartWith("2026-03-10T15:00:00"));
        });
    }

    [TestCase("webcal://example.com/a.ics", "https://example.com/a.ics")]
    [TestCase("https://example.com/a.ics", "https://example.com/a.ics")]
    public void Calendar_accepts_web_addresses(string url, string expected) =>
        Assert.That(CalendarPlugin.Address(new CalendarSource { Url = url }).ToString(), Is.EqualTo(expected));

    [TestCase("file:///etc/passwd")]
    [TestCase(null)]
    public void Calendar_refuses_other_addresses(string? url) =>
        Assert.That(() => CalendarPlugin.Address(new CalendarSource { Url = url }),
            Throws.InstanceOf<PluginConfigurationException>());

    [Test]
    public void Weather_needs_a_location() =>
        Assert.That(() => WeatherPlugin.ForecastUrl(new WeatherSettings()),
            Throws.InstanceOf<PluginConfigurationException>());

    [Test]
    public void Weather_address_and_data_follow_the_units()
    {
        var settings = new WeatherSettings { Latitude = 10.5, Longitude = -20.25, Units = "metric" };
        var forecast = new Forecast(new ForecastCurrent(12, 10, 3), new ForecastDaily(["2026-03-10"], [61], [14], [6]));

        var data = WeatherPlugin.ToData(settings, forecast);

        Assert.Multiple(() =>
        {
            Assert.That(WeatherPlugin.ForecastUrl(settings).Query,
                Does.Contain("latitude=10.5&longitude=-20.25").And.Contain("celsius"));
            Assert.That(data.Unit, Is.EqualTo("°C"));
            Assert.That(data.Days.Single(), Is.EqualTo(new WeatherDay("2026-03-10", 61, 14, 6)));
        });
    }
}
