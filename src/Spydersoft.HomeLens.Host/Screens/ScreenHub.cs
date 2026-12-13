using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Spydersoft.HomeLens.Host.Layouts;

namespace Spydersoft.HomeLens.Host.Screens;

/// <param name="Level">info or alert.</param>
/// <param name="EndsAt">For a timer, when it reaches zero.</param>
/// <param name="Camera">A Home Assistant camera to show.</param>
/// <param name="Screen">The one screen it is for; every screen when unset.</param>
/// <param name="Key">A notice replaces an earlier one with the same key.</param>
public sealed record Notice(
    Guid Id, string Title, string? Message, string Level, DateTimeOffset ExpiresAt, DateTimeOffset? EndsAt,
    string? Camera, Guid? Screen, string? Key = null);

/// <param name="Page">A page someone asked this screen to show in place of its own.</param>
public sealed record ScreenState(IReadOnlyList<Notice> Notices, LayoutInfo? Page, bool Asleep);

/// <summary>What is happening on the screens right now. Held in memory: a restart clears it.</summary>
public sealed class ScreenHub(TimeProvider time)
{
    private const int MaxNotices = 20;

    private readonly Lock _lock = new();
    private readonly List<Notice> _notices = [];
    // Guid.Empty holds what was asked of every screen.
    private readonly Dictionary<Guid, LayoutInfo?> _pages = [];
    private readonly Dictionary<Guid, bool> _asleep = [];
    private readonly List<Channel<bool>> _subscribers = [];

    public IReadOnlyList<Notice> Notices()
    {
        lock (_lock)
            return Current();
    }

    public void Post(Notice notice)
    {
        lock (_lock)
        {
            Current();
            _notices.RemoveAll(n => notice.Key is not null && n.Key == notice.Key);
            _notices.Add(notice);
            if (_notices.Count > MaxNotices)
                _notices.RemoveAt(0);
            Changed();
        }
    }

    /// <summary>Takes down one notice, or all of them.</summary>
    public void Dismiss(Guid? id = null)
    {
        lock (_lock)
        {
            _notices.RemoveAll(n => id is null || n.Id == id);
            Changed();
        }
    }

    public void Show(Guid? screen, LayoutInfo? page) => Set(_pages, screen, page);

    public void Sleep(Guid? screen, bool asleep) => Set(_asleep, screen, asleep);

    public ScreenState State(Guid? screen)
    {
        lock (_lock)
        {
            var own = screen ?? Guid.Empty;
            return new ScreenState(
                [.. Current().Where(n => n.Screen is null || n.Screen == screen)],
                _pages.TryGetValue(own, out var page) ? page : _pages.GetValueOrDefault(Guid.Empty),
                _asleep.TryGetValue(own, out var asleep) ? asleep : _asleep.GetValueOrDefault(Guid.Empty));
        }
    }

    /// <summary>The state now and after every change. Null whenever nothing changed for <paramref name="idle"/>.</summary>
    public async IAsyncEnumerable<ScreenState?> WatchAsync(
        Guid? screen, TimeSpan idle, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        lock (_lock)
            _subscribers.Add(changes);
        try
        {
            yield return State(screen);
            while (!cancellationToken.IsCancellationRequested)
            {
                var changed = false;
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeout.CancelAfter(idle);
                    try
                    {
                        changed = await changes.Reader.ReadAsync(timeout.Token);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }

                if (!cancellationToken.IsCancellationRequested)
                    yield return changed ? State(screen) : null;
            }
        }
        finally
        {
            lock (_lock)
                _subscribers.Remove(changes);
        }
    }

    private void Set<T>(Dictionary<Guid, T> values, Guid? screen, T value)
    {
        lock (_lock)
        {
            // Asking something of every screen replaces what was asked of one.
            if (screen is null)
                values.Clear();
            values[screen ?? Guid.Empty] = value;
            Changed();
        }
    }

    private List<Notice> Current()
    {
        _notices.RemoveAll(n => n.ExpiresAt <= time.GetUtcNow());
        return [.. _notices];
    }

    private void Changed()
    {
        foreach (var subscriber in _subscribers)
            subscriber.Writer.TryWrite(true);
    }
}
