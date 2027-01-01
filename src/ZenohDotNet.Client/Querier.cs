using System;
using System.Threading;
using System.Threading.Tasks;

namespace ZenohDotNet.Client;

/// <summary>
/// High-level async Zenoh querier for repeated queries on the same key expression.
/// </summary>
public sealed class Querier : IAsyncDisposable
{
    private readonly Native.Querier _nativeQuerier;
    private bool _disposed;

    /// <summary>
    /// Gets the key expression this querier is bound to.
    /// </summary>
    public string KeyExpression => _nativeQuerier.KeyExpression;

    internal Querier(Native.Session session, string keyExpr)
    {
        _nativeQuerier = session.DeclareQuerier(keyExpr);
    }

    /// <summary>
    /// Performs a get query and invokes the callback for each reply asynchronously.
    /// </summary>
    /// <param name="callback">Callback invoked for each reply sample.</param>
    /// <returns>A task representing the async operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when callback is null.</exception>
    /// <exception cref="Native.ZenohException">Thrown when the query fails.</exception>
    public Task GetAsync(Action<Sample> callback)
    {
        return GetAsync(callback, CancellationToken.None);
    }

    /// <summary>
    /// Performs a get query and invokes the callback for each reply asynchronously.
    /// </summary>
    /// <param name="callback">Callback invoked for each reply sample.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the async operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when callback is null.</exception>
    /// <exception cref="Native.ZenohException">Thrown when the query fails.</exception>
    public async Task GetAsync(Action<Sample> callback, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(callback);
        ThrowIfDisposed();

        await Task.Run(() => _nativeQuerier.Get(nativeSample =>
        {
            var sample = Session.ConvertNativeSample(nativeSample);
            callback(sample);
        }), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Performs a get query with a timeout and invokes the callback for each reply asynchronously.
    /// </summary>
    /// <param name="callback">Callback invoked for each reply sample.</param>
    /// <param name="timeout">The timeout duration.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the async operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when callback is null.</exception>
    /// <exception cref="TimeoutException">Thrown when the query exceeds the timeout.</exception>
    /// <exception cref="Native.ZenohException">Thrown when the query fails.</exception>
    public async Task GetAsync(Action<Sample> callback, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        ThrowIfDisposed();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            await GetAsync(callback, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The querier query for '{KeyExpression}' timed out after {timeout.TotalMilliseconds}ms.");
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>
    /// Asynchronously disposes the querier and releases all resources.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            await Task.Run(() => _nativeQuerier.Dispose()).ConfigureAwait(false);
            _disposed = true;
        }
    }
}
