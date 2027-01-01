using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace ZenohDotNet.Unity.Tests
{
    /// <summary>
    /// Tests for ZenohDotNet.Unity Liveliness functionality.
    /// </summary>
    public class LivelinessTests
    {
        [Test]
        public void LivelinessToken_Declare_Succeeds()
        {
            using var session = new ZenohDotNet.Native.Session();
            using var token = session.DeclareLivelinessToken("test/unity/liveliness/token");

            Assert.IsNotNull(token);
            Assert.AreEqual("test/unity/liveliness/token", token.KeyExpression);
        }

        [Test]
        public void LivelinessSubscriber_Declare_Succeeds()
        {
            using var session = new ZenohDotNet.Native.Session();
            using var subscriber = session.DeclareLivelinessSubscriber(
                "test/unity/liveliness/**",
                (keyExpr, isAlive) => { });

            Assert.IsNotNull(subscriber);
            Assert.AreEqual("test/unity/liveliness/**", subscriber.KeyExpression);
        }

        [Test]
        public void LivelinessGet_ReturnsDeclaredToken()
        {
            var baseKey = $"test/unity/liveliness/get/{Guid.NewGuid():N}";
            var tokenKey = $"{baseKey}/node1";

            using var session = new ZenohDotNet.Native.Session();
            using var token = session.DeclareLivelinessToken(tokenKey);

            var tokens = session.GetLivelinessTokens($"{baseKey}/**", TimeSpan.FromSeconds(2));

            CollectionAssert.Contains(tokens, tokenKey);
        }

        [UnityTest]
        public IEnumerator UnitySession_LivelinessGetAsync_And_GetLivelinessTokensAsync_Succeed() => UniTask.ToCoroutine(async () =>
        {
            var baseKey = $"test/unity/liveliness/async/{Guid.NewGuid():N}";
            var tokenKey1 = $"{baseKey}/node1";
            var tokenKey2 = $"{baseKey}/node2";

            using var session = await Session.OpenAsync();
            var token1 = await session.DeclareLivelinessTokenAsync(tokenKey1);
            using var token2 = await session.DeclareLivelinessTokenAsync(tokenKey2);

            await UniTask.Delay(100);

            var tokens = await session.GetLivelinessTokensAsync($"{baseKey}/**", TimeSpan.FromSeconds(2));
            CollectionAssert.Contains(tokens, tokenKey1);
            CollectionAssert.Contains(tokens, tokenKey2);

            var viaCallback = new List<string>();
            await session.LivelinessGetAsync($"{baseKey}/**", key =>
            {
                viaCallback.Add(key);
            }, TimeSpan.FromSeconds(2));

            // Allow UniTask.Post main-thread dispatch to run
            await UniTask.Yield();
            await UniTask.Yield();

            CollectionAssert.Contains(viaCallback, tokenKey1);
            CollectionAssert.Contains(viaCallback, tokenKey2);

            token1.Dispose();
            await UniTask.Delay(100);

            var remaining = await session.GetLivelinessTokensAsync($"{baseKey}/**", TimeSpan.FromSeconds(2));
            CollectionAssert.DoesNotContain(remaining, tokenKey1);
            CollectionAssert.Contains(remaining, tokenKey2);
        });
    }
}
