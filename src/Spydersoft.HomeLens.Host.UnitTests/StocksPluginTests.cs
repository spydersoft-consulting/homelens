using Spydersoft.HomeLens.Plugin.Stocks;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class StocksPluginTests
{
    [Test]
    public void Works_out_the_days_change_and_the_holdings_gain()
    {
        var quote = StocksPlugin.ToQuote(new Holding { Symbol = "ACME", Shares = 10, Cost = 8 },
            new ChartMeta(12, 10, "USD", "Acme"));

        Assert.Multiple(() =>
        {
            Assert.That(quote.ChangePercent, Is.EqualTo(20));
            Assert.That(quote.Value, Is.EqualTo(120));
            Assert.That(quote.Gain, Is.EqualTo(40));
            Assert.That(quote.GainPercent, Is.EqualTo(50));
        });
    }

    [Test]
    public void Shows_only_the_price_without_shares()
    {
        var quote = StocksPlugin.ToQuote(new Holding { Symbol = "ACME" }, new ChartMeta(12, 10, "USD", null));

        Assert.That(quote.Value, Is.Null);
    }
}
