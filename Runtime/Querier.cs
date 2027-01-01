using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace ZenohDotNet.Unity
{
    /// <summary>
    /// Unity-optimized Zenoh querier for repeated queries on the same key expression.
    /// </summary>
    public sealed class Querier : IDisposable
    {
        private readonly ZenohDotNet.Native.Querier _nativeQuerier;
        private bool _disposed;

        /// <summary>
        /// Gets the key expression this querier is bound to.
        /// </summary>
        public string KeyExpression => _nativeQuerier.KeyExpression;

        internal Querier(ZenohDotNet.Native.Session nativeSession, string keyExpr)
        {
            _nativeQuerier = nativeSession.DeclareQuerier(keyExpr);
        }

        /// <summary>
        /// Performs a get query and invokes the callback for each reply asynchronously.
        /// Reply callbacks will be invoked on the Unity main thread.
        /// </summary>
        /// <param name="callback">Callback invoked for each reply sample (runs on main thread).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A UniTask representing the async operation.</returns>
        /// <exception cref="ArgumentNullException">Thrown when callback is null.</exception>
        /// <exception cref="ZenohDotNet.Native.ZenohException">Thrown when the query fails.</exception>
        public async UniTask GetAsync(
            Action<Sample> callback,
            CancellationToken cancellationToken = default)
        {
            if (callback == null)
                throw new ArgumentNullException(nameof(callback));

            ThrowIfDisposed();

            await UniTask.RunOnThreadPool(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                Action<ZenohDotNet.Native.Sample> wrappedCallback = nativeSample =>
                {
                    var sample = new Sample(nativeSample.KeyExpression, nativeSample.Payload);
                    UniTask.Post(() => callback(sample));
                };

                _nativeQuerier.Get(wrappedCallback);
            }, cancellationToken: cancellationToken);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(Querier));
        }

        /// <summary>
        /// Disposes the querier and releases all resources.
        /// </summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _nativeQuerier?.Dispose();
                _disposed = true;
            }
        }
    }
}
