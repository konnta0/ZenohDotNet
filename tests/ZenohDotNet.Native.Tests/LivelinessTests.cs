using ZenohDotNet.Native;
using Xunit;

namespace ZenohDotNet.Native.Tests;

public class LivelinessTests
{
    [Fact]
    public void Session_DeclareLivelinessToken_Succeeds()
    {
        // Arrange
        using var session = new Session();

        // Act
        using var token = session.DeclareLivelinessToken("test/liveliness/token1");

        // Assert
        Assert.NotNull(token);
        Assert.Equal("test/liveliness/token1", token.KeyExpression);
    }

    [Fact]
    public void Session_DeclareLivelinessSubscriber_Succeeds()
    {
        // Arrange
        using var session = new Session();
        bool callbackInvoked = false;
        void Callback(string keyExpr, bool isAlive)
        {
            callbackInvoked = true;
        }

        // Act
        using var subscriber = session.DeclareLivelinessSubscriber("test/liveliness/**", Callback);

        // Assert
        Assert.NotNull(subscriber);
        Assert.Equal("test/liveliness/**", subscriber.KeyExpression);
    }

    [Fact]
    public void Session_GetZenohId_ReturnsNonEmptyString()
    {
        // Arrange
        using var session = new Session();

        // Act
        var zid = session.GetZenohId();

        // Assert
        Assert.NotNull(zid);
        Assert.NotEmpty(zid);
        // ZID is a 32-character hex string
        Assert.True(zid.Length >= 32, $"ZID should be at least 32 characters, but was {zid.Length}: {zid}");
    }

    [Fact]
    public void LivelinessSubscriber_ReceivesAliveAndDeadEvents()
    {
        var baseKey = $"test/native/liveliness/events/{Guid.NewGuid():N}";
        var tokenKey = $"{baseKey}/node1";
        var aliveReceived = new ManualResetEventSlim(false);
        var deadReceived = new ManualResetEventSlim(false);

        using var session = new Session();
        using var subscriber = session.DeclareLivelinessSubscriber($"{baseKey}/**", (key, isAlive) =>
        {
            if (key == tokenKey)
            {
                if (isAlive)
                    aliveReceived.Set();
                else
                    deadReceived.Set();
            }
        });

        Thread.Sleep(100);

        var token = session.DeclareLivelinessToken(tokenKey);
        Assert.True(aliveReceived.Wait(TimeSpan.FromSeconds(5)), "Alive event was not received");

        token.Dispose();
        Assert.True(deadReceived.Wait(TimeSpan.FromSeconds(5)), "Dead event was not received");
    }

    [Fact]
    public void Liveliness_NullArguments_ThrowsArgumentNullException()
    {
        using var session = new Session();

        Assert.Throws<ArgumentNullException>(() => session.DeclareLivelinessToken(null!));
        Assert.Throws<ArgumentNullException>(() => session.DeclareLivelinessSubscriber(null!, (_, _) => { }));
        Assert.Throws<ArgumentNullException>(() => session.DeclareLivelinessSubscriber("test/liveliness/**", null!));
        Assert.Throws<ArgumentNullException>(() => session.LivelinessGet(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => session.LivelinessGet("test/liveliness/**", null!));
        Assert.Throws<ArgumentNullException>(() => session.GetLivelinessTokens(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.LivelinessGet("test/liveliness/**", _ => { }, TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.GetLivelinessTokens("test/liveliness/**", TimeSpan.FromMilliseconds(-1)));
    }

    [Fact]
    public void Session_LivelinessGet_ReturnsCurrentlyAliveTokens()
    {
        var baseKey = $"test/native/liveliness/get/{Guid.NewGuid():N}";
        var token1Key = $"{baseKey}/node1";
        var token2Key = $"{baseKey}/node2";

        using var session = new Session();
        var token1 = session.DeclareLivelinessToken(token1Key);
        using var token2 = session.DeclareLivelinessToken(token2Key);

        Thread.Sleep(100);

        var viaCallback = new List<string>();
        session.LivelinessGet($"{baseKey}/**", key =>
        {
            lock (viaCallback)
            {
                viaCallback.Add(key);
            }
        }, TimeSpan.FromSeconds(2));

        Assert.Contains(token1Key, viaCallback);
        Assert.Contains(token2Key, viaCallback);

        var viaList = session.GetLivelinessTokens($"{baseKey}/**", TimeSpan.FromSeconds(2));
        Assert.Contains(token1Key, viaList);
        Assert.Contains(token2Key, viaList);

        // Dispose token1 and verify it is no longer returned
        token1.Dispose();
        Thread.Sleep(100);

        var afterDispose = session.GetLivelinessTokens($"{baseKey}/**");
        Assert.DoesNotContain(token1Key, afterDispose);
        Assert.Contains(token2Key, afterDispose);
    }

    [Fact]
    public void Session_GetLivelinessTokens_NoMatchingTokens_ReturnsEmpty()
    {
        var baseKey = $"test/native/liveliness/empty/{Guid.NewGuid():N}";
        using var session = new Session();

        var tokens = session.GetLivelinessTokens($"{baseKey}/**", TimeSpan.FromMilliseconds(500));

        Assert.Empty(tokens);
    }
}
