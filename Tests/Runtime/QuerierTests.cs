using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace ZenohDotNet.Unity.Tests
{
    /// <summary>
    /// Tests for ZenohDotNet.Unity Querier functionality.
    /// </summary>
    public class QuerierTests
    {
        [Test]
        public void NativeQuerier_Get_QueriesQueryableDeclaredOnAnotherThread()
        {
            var keyExpr = $"test/unity/native-querier/{Guid.NewGuid():N}";
            var ready = new ManualResetEventSlim(false);
            var stop = new ManualResetEventSlim(false);
            Exception threadError = null;

            using var session = new ZenohDotNet.Native.Session();

            var queryableThread = new Thread(() =>
            {
                try
                {
                    using var queryable = session.DeclareQueryable(keyExpr, query =>
                    {
                        Thread.Sleep(50);
                        query.Reply(keyExpr, "Hello from Unity worker thread");
                    });
                    ready.Set();
                    stop.Wait(TimeSpan.FromSeconds(10));
                }
                catch (Exception ex)
                {
                    threadError = ex;
                    ready.Set();
                }
            });
            queryableThread.Start();

            try
            {
                Assert.IsTrue(ready.Wait(TimeSpan.FromSeconds(5)));
                Assert.IsNull(threadError);
                Thread.Sleep(100);

                using var querier = session.DeclareQuerier(keyExpr);
                var replies = new List<string>();

                querier.Get(sample =>
                {
                    lock (replies)
                    {
                        replies.Add(sample.GetPayloadAsString());
                    }
                });

                Assert.AreEqual(1, replies.Count);
                Assert.AreEqual("Hello from Unity worker thread", replies[0]);
            }
            finally
            {
                stop.Set();
                queryableThread.Join(TimeSpan.FromSeconds(5));
            }
        }

        [UnityTest]
        public IEnumerator UnityQuerier_GetAsync_QueriesQueryableDeclaredOnAnotherThread() => UniTask.ToCoroutine(async () =>
        {
            var keyExpr = $"test/unity/querier-async/{Guid.NewGuid():N}";
            var ready = new ManualResetEventSlim(false);
            var stop = new ManualResetEventSlim(false);
            Exception threadError = null;

            var queryableThread = new Thread(() =>
            {
                try
                {
                    using var queryableSession = new ZenohDotNet.Native.Session();
                    using var queryable = queryableSession.DeclareQueryable(keyExpr, query =>
                    {
                        Thread.Sleep(50);
                        query.Reply(keyExpr, "Hello from separate Unity thread");
                    });
                    ready.Set();
                    stop.Wait(TimeSpan.FromSeconds(10));
                }
                catch (Exception ex)
                {
                    threadError = ex;
                    ready.Set();
                }
            });
            queryableThread.Start();

            try
            {
                Assert.IsTrue(ready.Wait(TimeSpan.FromSeconds(5)));
                Assert.IsNull(threadError);
                await UniTask.Delay(300);

                using var session = await Session.OpenAsync();
                using var querier = await session.DeclareQuerierAsync(keyExpr);

                var replies = new List<string>();
                await querier.GetAsync(sample =>
                {
                    replies.Add(sample.GetPayloadAsString());
                });

                // Allow UniTask.Post main-thread dispatch to run
                await UniTask.Yield();
                await UniTask.Yield();

                Assert.AreEqual(1, replies.Count);
                Assert.AreEqual("Hello from separate Unity thread", replies[0]);
            }
            finally
            {
                stop.Set();
                queryableThread.Join(TimeSpan.FromSeconds(5));
            }
        });
    }
}
