using System.Buffers.Text;
using System.Security.Cryptography;

namespace Spydersoft.HomeLens.Host.Auth;

public sealed record PairingStart(string Code, string PollToken, int ExpiresInSeconds);

public sealed record ApprovedPairing(string Name, string? Profile);

/// <summary>
/// Screens waiting to be approved, held in memory. A screen shows the code; only it holds the poll token that
/// collects the result.
/// </summary>
public sealed class PairingService(TimeProvider time)
{
    // No 0/O, 1/I/L: the code is read off a screen and typed.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 6;
    private const int MaxPending = 50;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly Lock _lock = new();
    private readonly List<Pending> _pending = [];

    public PairingStart? Start()
    {
        lock (_lock)
        {
            Prune();
            if (_pending.Count >= MaxPending)
                return null;

            string code;
            do
                code = RandomNumberGenerator.GetString(Alphabet, CodeLength);
            while (_pending.Any(p => p.Code == code));

            var pollToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
            _pending.Add(new Pending(code, pollToken, time.GetUtcNow() + Lifetime));
            return new PairingStart(code, pollToken, (int)Lifetime.TotalSeconds);
        }
    }

    public bool Approve(string code, ApprovedPairing approval)
    {
        var wanted = code.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        lock (_lock)
        {
            Prune();
            var pending = _pending.FirstOrDefault(p => p.Code == wanted && p.Approval is null);
            if (pending is null)
                return false;

            pending.Approval = approval;
            return true;
        }
    }

    /// <returns>Whether the request is still known, and its approval once given. An approval is returned once.</returns>
    public (bool Known, ApprovedPairing? Approval) Collect(string pollToken)
    {
        lock (_lock)
        {
            Prune();
            var pending = _pending.FirstOrDefault(p => p.PollToken == pollToken);
            if (pending?.Approval is not null)
                _pending.Remove(pending);
            return (pending is not null, pending?.Approval);
        }
    }

    private void Prune() => _pending.RemoveAll(p => p.Expires <= time.GetUtcNow());

    private sealed class Pending(string code, string pollToken, DateTimeOffset expires)
    {
        public string Code => code;
        public string PollToken => pollToken;
        public DateTimeOffset Expires => expires;
        public ApprovedPairing? Approval { get; set; }
    }
}
