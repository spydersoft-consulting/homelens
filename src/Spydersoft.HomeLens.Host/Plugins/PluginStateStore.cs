using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>The last state of each plugin, and the subscribers to its changes.</summary>
public sealed class PluginStateStore
{
    private readonly ConcurrentDictionary<string, PluginState> _states = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Channel<PluginState>, bool> _subscribers = new();

    public PluginState? Get(string id) => _states.GetValueOrDefault(id);

    public void Set(PluginState state)
    {
        _states[state.Id] = state;
        foreach (var subscriber in _subscribers.Keys)
            subscriber.Writer.TryWrite(state);
    }

    /// <summary>
    /// The current states, then every change, until cancelled. Null comes first and then whenever nothing has
    /// changed for <paramref name="idle"/>.
    /// </summary>
    public async IAsyncEnumerable<PluginState?> WatchAsync(
        TimeSpan idle, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateBounded<PluginState>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest
        });
        _subscribers[channel] = true;
        try
        {
            yield return null;
            foreach (var state in _states.Values)
                yield return state;

            while (!cancellationToken.IsCancellationRequested)
            {
                if (!await WaitAsync(channel.Reader, idle, cancellationToken))
                {
                    if (!cancellationToken.IsCancellationRequested)
                        yield return null;
                    continue;
                }

                while (channel.Reader.TryRead(out var state))
                    yield return state;
            }
        }
        finally
        {
            _subscribers.TryRemove(channel, out _);
        }
    }

    private static async Task<bool> WaitAsync(
        ChannelReader<PluginState> reader, TimeSpan idle, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(idle);
        try
        {
            return await reader.WaitToReadAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
