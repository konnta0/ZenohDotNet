using Xunit;

namespace ZenohDotNet.Client.Tests;

public class LivelinessTests
{
    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_DeclareLivelinessTokenAsync_Succeeds()
    {
        // Arrange
        await using var session = await Session.OpenAsync();

        // Act
        await using var token = await session.DeclareLivelinessTokenAsync("test/liveliness/token1");

        // Assert
        Assert.NotNull(token);
        Assert.Equal("test/liveliness/token1", token.KeyExpression);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_DeclareLivelinessSubscriberAsync_Succeeds()
    {
        // Arrange
        await using var session = await Session.OpenAsync();
        bool callbackInvoked = false;
        void Callback(string keyExpr, bool isAlive)
        {
            callbackInvoked = true;
        }

        // Act
        await using var subscriber = await session.DeclareLivelinessSubscriberAsync("test/liveliness/**", Callback);

        // Assert
        Assert.NotNull(subscriber);
        Assert.Equal("test/liveliness/**", subscriber.KeyExpression);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task LivelinessToken_DisposesCorrectly()
    {
        // Arrange
        await using var session = await Session.OpenAsync();
        var token = await session.DeclareLivelinessTokenAsync("test/liveliness/dispose-test");
        
        // Act & Assert - should not throw
        await token.DisposeAsync();
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task LivelinessSubscriber_DisposesCorrectly()
    {
        // Arrange
        await using var session = await Session.OpenAsync();
        var subscriber = await session.DeclareLivelinessSubscriberAsync("test/liveliness/**", (_, _) => { });
        
        // Act & Assert - should not throw
        await subscriber.DisposeAsync();
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_LivelinessGetAsync_And_GetLivelinessTokensAsync_Succeed()
    {
        var baseKey = $"test/client/liveliness/get/{Guid.NewGuid():N}";
        var tokenKey = $"{baseKey}/service1";

        await using var session = await Session.OpenAsync();
        await using var token = await session.DeclareLivelinessTokenAsync(tokenKey);

        await Task.Delay(100);

        var received = new List<string>();
        await session.LivelinessGetAsync($"{baseKey}/**", key =>
        {
            lock (received)
            {
                received.Add(key);
            }
        }, TimeSpan.FromSeconds(2));

        Assert.Contains(tokenKey, received);

        var tokens = await session.GetLivelinessTokensAsync($"{baseKey}/**", TimeSpan.FromSeconds(2));
        Assert.Contains(tokenKey, tokens);
    }

    [Fact]
    [Trait("Category", "RequiresNative")]
    public async Task Session_LivelinessGetAsync_InvalidArguments_Throw()
    {
        await using var session = await Session.OpenAsync();

        await Assert.ThrowsAsync<ArgumentNullException>(() => session.LivelinessGetAsync(null!, _ => { }));
        await Assert.ThrowsAsync<ArgumentNullException>(() => session.LivelinessGetAsync("test/**", null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => session.GetLivelinessTokensAsync(null!));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => session.LivelinessGetAsync("test/**", _ => { }, TimeSpan.Zero));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => session.GetLivelinessTokensAsync("test/**", TimeSpan.FromMilliseconds(-5)));
    }
}
