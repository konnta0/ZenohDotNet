using ZenohDotNet.Client;
using Xunit;

namespace ZenohDotNet.Client.Tests;

public class SessionTests
{
    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_OpenAsync_Succeeds()
    {
        // Act
        await using var session = await Session.OpenAsync();

        // Assert
        Assert.NotNull(session);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_OpenAsyncWithConfig_Succeeds()
    {
        // Arrange
        string config = "{}";

        // Act
        await using var session = await Session.OpenAsync(config);

        // Assert
        Assert.NotNull(session);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_DeclarePublisherAsync_Succeeds()
    {
        // Arrange
        await using var session = await Session.OpenAsync();

        // Act
        await using var publisher = await session.DeclarePublisherAsync("test/demo");

        // Assert
        Assert.NotNull(publisher);
        Assert.Equal("test/demo", publisher.KeyExpression);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_DeclareSubscriberAsync_Succeeds()
    {
        // Arrange
        await using var session = await Session.OpenAsync();
        bool callbackInvoked = false;
        void Callback(Sample sample)
        {
            callbackInvoked = true;
        }

        // Act
        await using var subscriber = await session.DeclareSubscriberAsync("test/demo", Callback);

        // Assert
        Assert.NotNull(subscriber);
        Assert.Equal("test/demo", subscriber.KeyExpression);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_DeclareQuerierAsync_And_GetAsync_Succeeds()
    {
        var keyExpr = $"test/client/querier/{Guid.NewGuid():N}";
        await using var session = await Session.OpenAsync();
        await using var queryable = await session.DeclareQueryableAsync(keyExpr, query =>
        {
            query.Reply(keyExpr, "client-querier-reply");
        });
        await using var querier = await session.DeclareQuerierAsync(keyExpr);

        Assert.Equal(keyExpr, querier.KeyExpression);

        await Task.Delay(100);

        var replies = new List<string>();
        await querier.GetAsync(sample =>
        {
            lock (replies)
            {
                replies.Add(sample.GetPayloadAsString());
            }
        });

        Assert.Single(replies);
        Assert.Equal("client-querier-reply", replies[0]);
    }
}
