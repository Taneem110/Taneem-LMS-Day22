using Microsoft.Extensions.Primitives;

namespace LeaveManagement.Api;

/// <summary>
/// Singleton that holds a CancellationToken used as an expiration signal for all
/// leave-related cache entries. Calling Invalidate() cancels the current token,
/// evicting every cache entry that registered it, then mints a fresh token for
/// subsequent cache writes.
/// </summary>
public sealed class LeaveCacheInvalidator
{
    private CancellationTokenSource _cts = new();

    public IChangeToken GetChangeToken() =>
        new CancellationChangeToken(_cts.Token);

    public void Invalidate()
    {
        var old = Interlocked.Exchange(ref _cts, new CancellationTokenSource());
        old.Cancel();
        old.Dispose();
    }
}
