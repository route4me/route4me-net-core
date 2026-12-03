using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ListenerErrorMessageTests
    {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task ClientCreationErrorsReachTheCaller(bool asynchronous, bool nested)
        {
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettingsV5.AccountProfile, "{}"))
            {
                var listenerError = new HttpListenerException(5, "listener unavailable");
                Exception error = nested ? (Exception)new IOException("client unavailable", listenerError) : listenerError;
                Route4MeConfig.HttpMessageHandlerFactory = () => throw error;
                var manager = new AccountProfileManagerV5("unused");
                ResultResponse failure;
                if (asynchronous)
                {
                    var result = await manager.GetAccountProfileAsync();
                    Assert.That(result.Item1, Is.Null);
                    failure = result.Item2;
                }
                else
                {
                    var profile = manager.GetAccountProfile(out failure);
                    Assert.That(profile, Is.Null);
                }

                Assert.That(transport.RequestCount, Is.Zero);
                Assert.That(failure.Status, Is.False);
                Assert.That(failure.Messages["Error"], Is.EqualTo(new[] { error.Message }));
                if (nested)
                    Assert.That(failure.Messages["InnerException Error"], Is.EqualTo(new[] { listenerError.Message }));
                else
                    Assert.That(failure.Messages.Count, Is.EqualTo(1));
            }
        }
    }
}