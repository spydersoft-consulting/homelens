using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Stocks;

public sealed class StocksSettings
{
    public List<Holding> Holdings { get; set; } = [];
}

public sealed class Holding
{
    [Display(Description = "As Yahoo Finance spells it, such as AAPL or VOD.L.")]
    public string? Symbol { get; set; }

    [Display(Description = "Leave empty to use the company's name.")]
    public string? Name { get; set; }

    [Display(Description = "Leave empty to show the price only.")]
    public double? Shares { get; set; }

    [Display(Name = "Cost per share")]
    public double? Cost { get; set; }
}

public sealed class StocksWidgetOptions
{
    [Display(Description = "A ticker is one moving line, to run along the top or bottom.")]
    [AllowedValues("list", "ticker")]
    public string Style { get; set; } = "list";

    [Display(Name = "Scroll speed", Description = "How fast it moves on a screen nobody touches.")]
    [AllowedValues("slow", "normal", "fast")]
    public string Speed { get; set; } = "normal";
}

public sealed record StocksData(IReadOnlyList<Quote> Quotes, IReadOnlyList<string> Problems);

/// <param name="Change">Since the previous close.</param>
/// <param name="Gain">Over what the holding cost.</param>
public sealed record Quote(
    string Symbol, string Name, string? Currency, double Price, double Change, double ChangePercent,
    double? Value, double? Gain, double? GainPercent);

public sealed record History(string Symbol, IReadOnlyList<PricePoint> Points);

public sealed record PricePoint(DateTimeOffset Time, double Close);

/// <summary>Prices from Yahoo Finance's chart address, which needs no key and carries no promise.</summary>
public sealed class StocksPlugin : IHomeLensPlugin, IPluginDetails
{
    private const string Address = "https://query1.finance.yahoo.com/v8/finance/chart/";

    public Type SettingsType => typeof(StocksSettings);

    public Type WidgetOptionsType => typeof(StocksWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(5);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var holdings = Holdings(context);
        if (holdings.Count == 0)
            throw new PluginConfigurationException("add a symbol");

        var quotes = new List<Quote>();
        var problems = new List<string>();
        foreach (var holding in holdings)
        {
            try
            {
                var chart = await ChartAsync(context, holding.Symbol!, "1d", "1d", cancellationToken);
                quotes.Add(ToQuote(holding, chart.Meta!));
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException)
            {
                problems.Add($"No price for {holding.Symbol}");
            }
        }

        if (quotes.Count == 0)
            throw new HttpRequestException("No symbol returned a price.");

        return new StocksData(quotes, problems);
    }

    /// <summary>The key is a symbol and a range, as in "AAPL:1y".</summary>
    public async Task<object?> DetailAsync(PluginContext context, string key, CancellationToken cancellationToken)
    {
        var parts = key.Split(':');
        var holding = Holdings(context).FirstOrDefault(h => string.Equals(h.Symbol, parts[0], StringComparison.OrdinalIgnoreCase));
        var range = parts.ElementAtOrDefault(1) switch { "1m" => "1mo", "6m" => "6mo", "1y" => "1y", "5y" => "5y", _ => null };
        if (parts.Length != 2 || holding is null || range is null)
            return null;

        var chart = await ChartAsync(context, holding.Symbol!, range, range == "5y" ? "1wk" : "1d", cancellationToken);
        var closes = chart.Indicators?.Quote?.FirstOrDefault()?.Close ?? [];
        return new History(holding.Symbol!,
        [
            .. (chart.Timestamp ?? []).Zip(closes)
                .Where(p => p.Second is not null)
                .Select(p => new PricePoint(DateTimeOffset.FromUnixTimeSeconds(p.First), p.Second!.Value))
        ]);
    }

    public static Quote ToQuote(Holding holding, ChartMeta meta)
    {
        var price = meta.RegularMarketPrice;
        var previous = meta.ChartPreviousClose ?? price;
        var value = holding.Shares * price;
        var paid = holding.Shares * holding.Cost;
        return new Quote(
            holding.Symbol!, string.IsNullOrWhiteSpace(holding.Name) ? meta.ShortName ?? holding.Symbol! : holding.Name,
            meta.Currency, price, price - previous, previous == 0 ? 0 : (price - previous) / previous * 100,
            value, value - paid, paid is > 0 ? (value - paid) / paid * 100 : null);
    }

    private static List<Holding> Holdings(PluginContext context) =>
        [.. context.SettingsAs<StocksSettings>().Holdings.Where(h => !string.IsNullOrWhiteSpace(h.Symbol))];

    private static async Task<ChartResult> ChartAsync(PluginContext context, string symbol, string range,
        string interval, CancellationToken cancellationToken)
    {
        var reply = await context.Http.GetFromJsonAsync<ChartReply>(
            $"{Address}{Uri.EscapeDataString(symbol.Trim())}?range={range}&interval={interval}", cancellationToken);
        return reply?.Chart?.Result?.FirstOrDefault() is { Meta: not null } result
            ? result
            : throw new HttpRequestException("No result.");
    }
}

public sealed record ChartReply(ChartBody? Chart);

public sealed record ChartBody(List<ChartResult>? Result);

public sealed record ChartResult(ChartMeta? Meta, List<long>? Timestamp, ChartIndicators? Indicators);

public sealed record ChartMeta(double RegularMarketPrice, double? ChartPreviousClose, string? Currency, string? ShortName);

public sealed record ChartIndicators(List<ChartSeries>? Quote);

public sealed record ChartSeries(List<double?>? Close);
