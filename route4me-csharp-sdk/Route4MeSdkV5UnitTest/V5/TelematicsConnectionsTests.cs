using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSdkV5UnitTest.V5
{
    /// <summary>
    ///     Offline tests: the V5 telematics connection methods send no request and return a clear error.
    /// </summary>
    [TestFixture]
    public class TelematicsConnectionsTests
    {
        private const string ApiKey = "00000000000000000000000000000000";

        private static readonly ConnectionParameters Parameters = new ConnectionParameters
        {
            ConnectionToken = "test-token",
            Name = "test connection"
        };

#pragma warning disable CS0618 // The tests call the obsolete methods on purpose
        private static IEnumerable<TestCaseData> Calls()
        {
            var manager = new TelematicsManagerV5(ApiKey);
            var facade = new Route4MeManagerV5(ApiKey);

            yield return Sync("Manager.GetAll", () => (manager.GetTelematicsConnections(out var r), r), null);
            yield return Async("Manager.GetAllAsync", manager.GetTelematicsConnectionsAsync, null);
            yield return Sync("Manager.Get", () => (manager.GetTelematicsConnectionByToken(Parameters, out var r), r), "Get");
            yield return Async("Manager.GetAsync", () => manager.GetTelematicsConnectionByTokenAsync(Parameters), "Get");
            yield return Sync("Manager.Register", () => (manager.RegisterTelematicsConnection(Parameters, out var r), r), "Create");
            yield return Async("Manager.RegisterAsync", () => manager.RegisterTelematicsConnectionAsync(Parameters), "Create");
            yield return Sync("Manager.Delete", () => (manager.DeleteTelematicsConnection(Parameters, out var r), r), "Delete");
            yield return Async("Manager.DeleteAsync", () => manager.DeleteTelematicsConnectionAsync(Parameters), "Delete");
            yield return Sync("Manager.Update", () => (manager.UpdateTelematicsConnection(Parameters, out var r), r), "Update");
            yield return Async("Manager.UpdateAsync", () => manager.UpdateTelematicsConnectionAsync(Parameters), "Update");

            yield return Sync("Facade.GetAll", () => (facade.GetTelematicsConnections(out var r), r), null);
            yield return Async("Facade.GetAllAsync", facade.GetTelematicsConnectionsAsync, null);
            yield return Sync("Facade.Get", () => (facade.GetTelematicsConnectionByToken(Parameters, out var r), r), "Get");
            yield return Async("Facade.GetAsync", () => facade.GetTelematicsConnectionByTokenAsync(Parameters), "Get");
            yield return Sync("Facade.Register", () => (facade.RegisterTelematicsConnection(Parameters, out var r), r), "Create");
            yield return Async("Facade.RegisterAsync", () => facade.RegisterTelematicsConnectionAsync(Parameters), "Create");
            yield return Sync("Facade.Delete", () => (facade.DeleteTelematicsConnection(Parameters, out var r), r), "Delete");
            yield return Async("Facade.DeleteAsync", () => facade.DeleteTelematicsConnectionAsync(Parameters), "Delete");
            yield return Sync("Facade.Update", () => (facade.UpdateTelematicsConnection(Parameters, out var r), r), "Update");
            yield return Async("Facade.UpdateAsync", () => facade.UpdateTelematicsConnectionAsync(Parameters), "Update");
        }
#pragma warning restore CS0618

        [TestCaseSource(nameof(Calls))]
        public async Task SendsNoRequestAndReturnsError(Func<Task<(object, ResultResponse)>> call, string v4Operation)
        {
            var originalFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => new RecordingHandler();
            RecordingHandler.Requests.Clear();

            try
            {
                var (result, resultResponse) = await call();

                Assert.That(RecordingHandler.Requests, Is.Empty, "No request may be sent");
                Assert.That(result, Is.Null);
                Assert.That(resultResponse, Is.Not.Null);
                Assert.That(resultResponse.Status, Is.False);

                var message = resultResponse.Messages["Error"].Single();
                Assert.That(message, Does.Contain("no longer sends a request"));

                if (v4Operation != null)
                {
                    var v4Method = v4Operation + "TelematicsConnection";
                    Assert.That(message, Does.Contain("Route4MeManager." + v4Method + " "));
                    Assert.That(typeof(Route4MeManager).GetMethod(v4Method), Is.Not.Null);
                    Assert.That(typeof(Route4MeManager).GetMethod(v4Method + "Async"), Is.Not.Null);
                }
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = originalFactory;
            }
        }

        private static TestCaseData Sync<T>(string name, Func<(T, ResultResponse)> call, string v4Operation)
        {
            Func<Task<(object, ResultResponse)>> wrapped = () =>
            {
                var (result, resultResponse) = call();
                return Task.FromResult(((object)result, resultResponse));
            };

            return new TestCaseData(wrapped, v4Operation).SetName("SendsNoRequest." + name);
        }

        private static TestCaseData Async<T>(string name, Func<Task<Tuple<T, ResultResponse>>> call, string v4Operation)
        {
            Func<Task<(object, ResultResponse)>> wrapped = async () =>
            {
                var response = await call();
                return (response.Item1, response.Item2);
            };

            return new TestCaseData(wrapped, v4Operation).SetName("SendsNoRequest." + name);
        }

        /// <summary>
        ///     Records the requests and answers them itself, so nothing reaches the network.
        ///     The SDK keeps an HttpClient per host, so the record is shared by all instances.
        /// </summary>
        private class RecordingHandler : HttpMessageHandler
        {
            public static readonly List<string> Requests = new List<string>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Requests.Add($"{request.Method} {request.RequestUri}");

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("null", Encoding.UTF8, "application/json")
                });
            }
        }
    }
}