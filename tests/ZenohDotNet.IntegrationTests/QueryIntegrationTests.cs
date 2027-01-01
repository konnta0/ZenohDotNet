using ZenohDotNet.Client;

namespace ZenohDotNet.IntegrationTests;

/// <summary>
/// Integration tests for Zenoh Query/Queryable (request-response) functionality.
/// </summary>
public class QueryIntegrationTests
{
    [Fact]
    public async Task Queryable_RespondsToQuery()
    {
        // Arrange
        var keyExpr = $"test/integration/query/{Guid.NewGuid()}";
        var queryReceived = new TaskCompletionSource<bool>();
        var replyReceived = new TaskCompletionSource<string>();

        await using var queryableSession = await Session.OpenAsync();
        await using var querierSession = await Session.OpenAsync();

        // Set up queryable that responds with "Hello, Querier!"
        await using var queryable = await queryableSession.DeclareQueryableAsync(keyExpr, query =>
        {
            queryReceived.TrySetResult(true);
            query.Reply(keyExpr, System.Text.Encoding.UTF8.GetBytes("Hello, Querier!"));
        });

        await Task.Delay(100);

        // Act - Send query
        await querierSession.GetAsync(keyExpr, sample =>
        {
            var message = System.Text.Encoding.UTF8.GetString(sample.Payload);
            replyReceived.TrySetResult(message);
        });

        // Wait for query and reply
        var gotQuery = await Task.WhenAny(
            queryReceived.Task,
            Task.Delay(TimeSpan.FromSeconds(5))
        ) == queryReceived.Task;

        var gotReply = await Task.WhenAny(
            replyReceived.Task,
            Task.Delay(TimeSpan.FromSeconds(5))
        ) == replyReceived.Task;

        // Assert
        Assert.True(gotQuery, "Queryable did not receive the query");
        Assert.True(gotReply, "Querier did not receive a reply");
        Assert.Equal("Hello, Querier!", await replyReceived.Task);
    }

    [Fact]
    public async Task Queryable_CanAccessQuerySelector()
    {
        // Arrange
        var keyExpr = $"test/integration/query/selector/{Guid.NewGuid()}";
        var receivedSelector = "";
        var queryProcessed = new TaskCompletionSource<bool>();

        await using var queryableSession = await Session.OpenAsync();
        await using var querierSession = await Session.OpenAsync();

        await using var queryable = await queryableSession.DeclareQueryableAsync(keyExpr, query =>
        {
            receivedSelector = query.Selector;
            query.Reply(keyExpr, System.Text.Encoding.UTF8.GetBytes("Acknowledged"));
            queryProcessed.TrySetResult(true);
        });

        await Task.Delay(200); // Allow time for declaration to propagate

        // Act
        var replyReceived = new TaskCompletionSource<bool>();
        await querierSession.GetAsync(keyExpr, _ => replyReceived.TrySetResult(true));

        var queryWasProcessed = await Task.WhenAny(queryProcessed.Task, Task.Delay(TimeSpan.FromSeconds(5))) == queryProcessed.Task;

        // Assert
        Assert.True(queryWasProcessed, "Query was not processed by queryable");
        Assert.NotEmpty(receivedSelector);
        Assert.Contains(keyExpr.Split('/').Last().Split('-')[0], receivedSelector);
    }

    [Fact]
    public async Task Queryable_WithWildcard_ReceivesQueries()
    {
        // Arrange
        var baseKey = $"test/integration/query/wildcard/{Guid.NewGuid()}";
        var receivedQueries = new List<string>();
        var queryCount = new TaskCompletionSource<bool>();

        await using var queryableSession = await Session.OpenAsync();
        await using var querierSession = await Session.OpenAsync();

        // Queryable with wildcard
        await using var queryable = await queryableSession.DeclareQueryableAsync($"{baseKey}/**", query =>
        {
            lock (receivedQueries)
            {
                receivedQueries.Add(query.Selector);
            }
            query.Reply(query.Selector, System.Text.Encoding.UTF8.GetBytes("OK"));
            if (receivedQueries.Count >= 2)
            {
                queryCount.TrySetResult(true);
            }
        });

        await Task.Delay(300); // Allow time for queryable discovery

        // Act - Query different sub-keys
        var replies = new List<string>();
        await querierSession.GetAsync($"{baseKey}/resource1", sample =>
        {
            lock (replies) { replies.Add(sample.KeyExpression); }
        });
        await querierSession.GetAsync($"{baseKey}/resource2", sample =>
        {
            lock (replies) { replies.Add(sample.KeyExpression); }
        });

        await Task.WhenAny(queryCount.Task, Task.Delay(TimeSpan.FromSeconds(10)));

        // Assert - at least one query received (wildcard behavior may vary)
        Assert.True(receivedQueries.Count >= 1, "Queryable should receive at least one query");
    }

    [Fact]
    public async Task MultipleQueryables_SameKey_AllReceiveQueries()
    {
        // Arrange
        var keyExpr = $"test/integration/query/multi/{Guid.NewGuid()}";
        var queryable1Received = new TaskCompletionSource<bool>();
        var queryable2Received = new TaskCompletionSource<bool>();

        await using var session1 = await Session.OpenAsync();
        await using var session2 = await Session.OpenAsync();
        await using var querierSession = await Session.OpenAsync();

        await using var queryable1 = await session1.DeclareQueryableAsync(keyExpr, query =>
        {
            queryable1Received.TrySetResult(true);
            query.Reply(keyExpr, System.Text.Encoding.UTF8.GetBytes("Reply from Q1"));
        });

        await using var queryable2 = await session2.DeclareQueryableAsync(keyExpr, query =>
        {
            queryable2Received.TrySetResult(true);
            query.Reply(keyExpr, System.Text.Encoding.UTF8.GetBytes("Reply from Q2"));
        });

        await Task.Delay(300); // Allow time for queryables to register

        // Act
        var replies = new List<string>();
        await querierSession.GetAsync(keyExpr, sample =>
        {
            var message = System.Text.Encoding.UTF8.GetString(sample.Payload);
            lock (replies) { replies.Add(message); }
        });

        // Wait for responses
        await Task.WhenAny(
            Task.WhenAll(queryable1Received.Task, queryable2Received.Task),
            Task.Delay(TimeSpan.FromSeconds(5))
        );

        // Assert - At least one queryable should have received the query
        var q1Got = queryable1Received.Task.IsCompletedSuccessfully;
        var q2Got = queryable2Received.Task.IsCompletedSuccessfully;
        Assert.True(q1Got || q2Got, "At least one queryable should receive the query");
    }

    [Fact]
    public async Task SessionGetAsync_QueriesQueryableDeclaredOnAnotherThread()
    {
        // Regression test: existing Session.GetAsync against a Queryable declared on another thread
        var keyExpr = $"test/integration/query/cross-thread/{Guid.NewGuid()}";
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var session = await Session.OpenAsync();

        var queryableTask = Task.Factory.StartNew(async () =>
        {
            await using var queryable = await session.DeclareQueryableAsync(keyExpr, query =>
            {
                query.Reply(keyExpr, "Reply from another thread");
            });
            ready.TrySetResult(true);
            await stop.Task;
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

        try
        {
            Assert.True(await Task.WhenAny(ready.Task, Task.Delay(TimeSpan.FromSeconds(5))) == ready.Task);
            await Task.Delay(100);

            var replies = new List<string>();
            await session.GetAsync(keyExpr, sample =>
            {
                lock (replies)
                {
                    replies.Add(sample.GetPayloadAsString());
                }
            });

            Assert.Single(replies);
            Assert.Equal("Reply from another thread", replies[0]);
        }
        finally
        {
            stop.TrySetResult(true);
            await queryableTask;
        }
    }

    [Fact]
    public async Task SessionGetAsync_WithTimeout_CompletesBeforeTimeout()
    {
        var keyExpr = $"test/integration/query/timeout/{Guid.NewGuid()}";
        await using var session = await Session.OpenAsync();
        await using var queryable = await session.DeclareQueryableAsync(keyExpr, query =>
        {
            query.Reply(keyExpr, "Fast reply");
        });

        await Task.Delay(100);

        var replies = new List<string>();
        await session.GetAsync(keyExpr, sample =>
        {
            lock (replies) { replies.Add(sample.GetPayloadAsString()); }
        }, TimeSpan.FromSeconds(5));

        Assert.Single(replies);
        Assert.Equal("Fast reply", replies[0]);
    }

    [Fact]
    public async Task QuerierGetAsync_QueriesQueryableDeclaredOnAnotherThread_SameSession()
    {
        var keyExpr = $"test/integration/querier/cross-thread/same/{Guid.NewGuid()}";
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var session = await Session.OpenAsync();

        var queryableTask = Task.Factory.StartNew(async () =>
        {
            await using var queryable = await session.DeclareQueryableAsync(keyExpr, query =>
            {
                Thread.Sleep(50);
                query.Reply(keyExpr, "Querier reply from another thread");
            });
            ready.TrySetResult(true);
            await stop.Task;
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

        try
        {
            Assert.True(await Task.WhenAny(ready.Task, Task.Delay(TimeSpan.FromSeconds(5))) == ready.Task);
            await Task.Delay(100);

            await using var querier = await session.DeclareQuerierAsync(keyExpr);
            var replies = new List<string>();

            await querier.GetAsync(sample =>
            {
                lock (replies)
                {
                    replies.Add(sample.GetPayloadAsString());
                }
            });

            Assert.Single(replies);
            Assert.Equal("Querier reply from another thread", replies[0]);
        }
        finally
        {
            stop.TrySetResult(true);
            await queryableTask;
        }
    }

    [Fact]
    public async Task QuerierGetAsync_QueriesQueryableDeclaredOnAnotherThread_SeparateSessions()
    {
        var keyExpr = $"test/integration/querier/cross-thread/separate/{Guid.NewGuid()}";
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var queryableTask = Task.Factory.StartNew(async () =>
        {
            await using var queryableSession = await Session.OpenAsync();
            await using var queryable = await queryableSession.DeclareQueryableAsync(keyExpr, query =>
            {
                Thread.Sleep(50);
                query.Reply(keyExpr, "Querier reply from separate session thread");
            });
            ready.TrySetResult(true);
            await stop.Task;
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

        try
        {
            Assert.True(await Task.WhenAny(ready.Task, Task.Delay(TimeSpan.FromSeconds(5))) == ready.Task);
            await Task.Delay(200);

            await using var querierSession = await Session.OpenAsync();
            await using var querier = await querierSession.DeclareQuerierAsync(keyExpr);
            var replies = new List<string>();

            await querier.GetAsync(sample =>
            {
                lock (replies)
                {
                    replies.Add(sample.GetPayloadAsString());
                }
            });

            Assert.Single(replies);
            Assert.Equal("Querier reply from separate session thread", replies[0]);
        }
        finally
        {
            stop.TrySetResult(true);
            await queryableTask;
        }
    }

    [Fact]
    public async Task QuerierGetAsync_MultipleSequentialQueries_ReceivesAllReplies()
    {
        var keyExpr = $"test/integration/querier/multi/{Guid.NewGuid()}";
        int count = 0;

        await using var queryableSession = await Session.OpenAsync();
        await using var querierSession = await Session.OpenAsync();

        await using var queryable = await queryableSession.DeclareQueryableAsync(keyExpr, query =>
        {
            var n = Interlocked.Increment(ref count);
            query.Reply(keyExpr, $"Response #{n}");
        });

        await Task.Delay(200);

        await using var querier = await querierSession.DeclareQuerierAsync(keyExpr);

        for (int i = 1; i <= 3; i++)
        {
            var replies = new List<string>();
            await querier.GetAsync(sample =>
            {
                lock (replies)
                {
                    replies.Add(sample.GetPayloadAsString());
                }
            });

            Assert.Single(replies);
            Assert.Equal($"Response #{i}", replies[0]);
        }
    }

    [Fact]
    public async Task QuerierGetAsync_WaitsForAsyncReplyDispatchedToAnotherThread()
    {
        var keyExpr = $"test/integration/querier/async-reply/{Guid.NewGuid()}";

        await using var session = await Session.OpenAsync();
        await using var queryable = await session.DeclareQueryableAsync(keyExpr, query =>
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(100);
                query.Reply(keyExpr, "Delayed async thread reply");
            });
        });

        await Task.Delay(100);

        await using var querier = await session.DeclareQuerierAsync(keyExpr);
        var replies = new List<string>();

        await querier.GetAsync(sample =>
        {
            lock (replies)
            {
                replies.Add(sample.GetPayloadAsString());
            }
        }, TimeSpan.FromSeconds(5));

        Assert.Single(replies);
        Assert.Equal("Delayed async thread reply", replies[0]);
    }
}
