using ZenohDotNet.Native;
using Xunit;

namespace ZenohDotNet.Native.Tests;

public class SessionTests
{
    [Fact]
    public void Session_OpenAndClose_Succeeds()
    {
        // Arrange & Act
        using var session = new Session();

        // Assert
        Assert.NotNull(session);
    }

    [Fact]
    public void Session_OpenWithConfig_Succeeds()
    {
        // Arrange
        string config = "{}";

        // Act
        using var session = new Session(config);

        // Assert
        Assert.NotNull(session);
    }

    [Fact]
    public void Session_DeclarePublisher_Succeeds()
    {
        // Arrange
        using var session = new Session();

        // Act
        using var publisher = session.DeclarePublisher("test/demo");

        // Assert
        Assert.NotNull(publisher);
        Assert.Equal("test/demo", publisher.KeyExpression);
    }

    [Fact]
    public void Session_DeclarePublisher_WithNullKeyExpr_ThrowsException()
    {
        // Arrange
        using var session = new Session();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => session.DeclarePublisher(null!));
    }

    [Fact]
    public void Session_DeclareSubscriber_Succeeds()
    {
        // Arrange
        using var session = new Session();
        bool callbackInvoked = false;
        void Callback(Sample sample)
        {
            callbackInvoked = true;
        }

        // Act
        using var subscriber = session.DeclareSubscriber("test/demo", Callback);

        // Assert
        Assert.NotNull(subscriber);
        Assert.Equal("test/demo", subscriber.KeyExpression);
    }

    [Fact]
    public void Session_DeclareSubscriber_WithNullCallback_ThrowsException()
    {
        // Arrange
        using var session = new Session();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            session.DeclareSubscriber("test/demo", null!));
    }

    [Fact]
    public void Session_Get_WithQueryable_ReceivesReply()
    {
        // Arrange
        var keyExpr = $"test/native/get/{Guid.NewGuid():N}";
        var replies = new List<Sample>();

        using var session = new Session();
        using var queryable = session.DeclareQueryable(keyExpr, query =>
        {
            query.Reply(keyExpr, "native-reply");
        });

        Thread.Sleep(100);

        // Act
        session.Get(keyExpr, sample => replies.Add(sample));

        // Assert
        Assert.Single(replies);
        Assert.Equal(keyExpr, replies[0].KeyExpression);
        Assert.Equal("native-reply", replies[0].GetPayloadAsString());
    }

    [Fact]
    public void Session_Get_NullArguments_ThrowsArgumentNullException()
    {
        using var session = new Session();

        Assert.Throws<ArgumentNullException>(() => session.Get(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => session.Get("test/demo", null!));
    }

    [Fact]
    public void Session_DeclareQueryable_NullArguments_ThrowsArgumentNullException()
    {
        using var session = new Session();

        Assert.Throws<ArgumentNullException>(() => session.DeclareQueryable(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => session.DeclareQueryable("test/demo", null!));
    }

    [Fact]
    public void Session_AfterDispose_ThrowsObjectDisposedException()
    {
        var session = new Session();
        session.Dispose();

        Assert.Throws<ObjectDisposedException>(() => session.DeclarePublisher("test/demo"));
        Assert.Throws<ObjectDisposedException>(() => session.DeclareSubscriber("test/demo", _ => { }));
        Assert.Throws<ObjectDisposedException>(() => session.DeclareQueryable("test/demo", _ => { }));
        Assert.Throws<ObjectDisposedException>(() => session.DeclareQuerier("test/demo"));
        Assert.Throws<ObjectDisposedException>(() => session.Get("test/demo", _ => { }));
        Assert.Throws<ObjectDisposedException>(() => session.DeclareLivelinessToken("test/demo"));
        Assert.Throws<ObjectDisposedException>(() => session.DeclareLivelinessSubscriber("test/demo", (_, _) => { }));
        Assert.Throws<ObjectDisposedException>(() => session.LivelinessGet("test/demo", _ => { }));
        Assert.Throws<ObjectDisposedException>(() => session.GetLivelinessTokens("test/demo"));
    }
}
