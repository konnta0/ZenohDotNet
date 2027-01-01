using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;

namespace ZenohDotNet.Native.Tests
{
    public class QuerierTests
    {
        [Fact]
        public void DeclareQuerier_ValidKeyExpr_ReturnsQuerier()
        {
            using var session = new Session();
            using var querier = session.DeclareQuerier("querier/test/**");

            Assert.NotNull(querier);
            Assert.Equal("querier/test/**", querier.KeyExpression);
        }

        [Fact]
        public void Querier_Get_ReceivesReplies()
        {
            var keyExpr = "querier/get/" + Guid.NewGuid().ToString("N");
            var replies = new List<Sample>();

            using var session = new Session();
            using var queryable = session.DeclareQueryable(keyExpr, query =>
            {
                query.Reply(keyExpr, "Hello from queryable");
            });
            using var querier = session.DeclareQuerier(keyExpr);

            Thread.Sleep(100);

            querier.Get(sample =>
            {
                lock (replies)
                {
                    replies.Add(sample);
                }
            });

            Assert.Single(replies);
            Assert.Equal("Hello from queryable", replies[0].GetPayloadAsString());
        }

        [Fact]
        public void Querier_MultipleGet_ReceivesReplies()
        {
            var keyExpr = "querier/multi/" + Guid.NewGuid().ToString("N");
            int queryCount = 0;

            using var session = new Session();
            using var queryable = session.DeclareQueryable(keyExpr, query =>
            {
                var count = Interlocked.Increment(ref queryCount);
                query.Reply(keyExpr, $"Reply {count}");
            });
            using var querier = session.DeclareQuerier(keyExpr);

            Thread.Sleep(100);

            for (int i = 0; i < 3; i++)
            {
                var replies = new List<Sample>();

                querier.Get(sample =>
                {
                    lock (replies)
                    {
                        replies.Add(sample);
                    }
                });

                Assert.Single(replies);
                Assert.Equal($"Reply {i + 1}", replies[0].GetPayloadAsString());
            }

            Assert.Equal(3, queryCount);
        }

        [Fact]
        public void Querier_Get_QueriesQueryableDeclaredOnAnotherThread()
        {
            var keyExpr = "querier/cross-thread/" + Guid.NewGuid().ToString("N");
            var ready = new ManualResetEventSlim(false);
            var stop = new ManualResetEventSlim(false);
            Exception? threadError = null;

            using var session = new Session();

            var queryableThread = new Thread(() =>
            {
                try
                {
                    using var queryable = session.DeclareQueryable(keyExpr, query =>
                    {
                        Thread.Sleep(50);
                        query.Reply(keyExpr, "Reply from worker thread");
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
                Assert.True(ready.Wait(TimeSpan.FromSeconds(5)));
                Assert.Null(threadError);
                Thread.Sleep(100);

                using var querier = session.DeclareQuerier(keyExpr);
                var replies = new List<Sample>();

                querier.Get(sample =>
                {
                    lock (replies)
                    {
                        replies.Add(sample);
                    }
                });

                Assert.Single(replies);
                Assert.Equal("Reply from worker thread", replies[0].GetPayloadAsString());
            }
            finally
            {
                stop.Set();
                queryableThread.Join(TimeSpan.FromSeconds(5));
            }
        }

        [Fact]
        public void Querier_NullCallbackOrDisposed_ThrowsExpectedException()
        {
            using var session = new Session();
            var querier = session.DeclareQuerier("querier/validation/test");

            Assert.Throws<ArgumentNullException>(() => querier.Get(null!));

            querier.Dispose();
            Assert.Throws<ObjectDisposedException>(() => querier.Get(_ => { }));
        }
    }
}
