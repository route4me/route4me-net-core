using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GetResponseStreamTests
    {
        [Test]
        public Task DataContractGetDisposesStreamAfterSuccess()
        {
            return AssertJsonSuccess(false);
        }

        [Test]
        public Task NewtonsoftGetDisposesStreamAfterSuccess()
        {
            return AssertJsonSuccess(true);
        }

        [Test]
        public Task DataContractGetDisposesStreamAfterInvalidJson()
        {
            return AssertJsonFailure(false);
        }

        [Test]
        public Task NewtonsoftGetDisposesStreamAfterInvalidJson()
        {
            return AssertJsonFailure(true);
        }

        [Test]
        public async Task StringGetPreservesResponseAndDisposesStream()
        {
            var stream = new TrackingStream("plain response");
            var response = await GetAsync<string>(stream, true, false);

            Assert.That(stream.IsDisposed, Is.True);
            Assert.That(response.Item1, Is.EqualTo("plain response"));
            Assert.That(response.Item2, Is.Empty);
        }

        private static async Task AssertJsonSuccess(bool useNewtonsoft)
        {
            var stream = new TrackingStream("{\"value\":\"completed\"}");
            var response = await GetAsync<ResponsePayload>(stream, false, useNewtonsoft);

            Assert.That(stream.IsDisposed, Is.True);
            Assert.That(response.Item1, Is.Not.Null);
            Assert.That(response.Item1.Value, Is.EqualTo("completed"));
            Assert.That(response.Item2, Is.Empty);
        }

        private static async Task AssertJsonFailure(bool useNewtonsoft)
        {
            var stream = new TrackingStream("{");
            var response = await GetAsync<ResponsePayload>(stream, false, useNewtonsoft);

            Assert.That(stream.IsDisposed, Is.True);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null.And.Not.Empty);
        }

        private static async Task<Tuple<T, string>> GetAsync<T>(TrackingStream stream, bool isString,
            bool useNewtonsoft) where T : class
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            var handler = new StreamResponseHandler(stream);
            try
            {
                Route4MeConfig.HttpMessageHandlerFactory = () => handler;

                // Select the common helper to exercise every response parser with an isolated origin.
                var method = typeof(Route4MeManager)
                    .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                    .Single(candidate => candidate.Name == "GetJsonObjectFromAPIAsync" &&
                        candidate.IsGenericMethodDefinition && candidate.GetParameters().Length == 6)
                    .MakeGenericMethod(typeof(T));
                var task = (Task<Tuple<T, string>>)method.Invoke(new Route4MeManager("unused"), new object[]
                {
                    new GenericParameters(), $"https://{Guid.NewGuid():N}.invalid/response", HttpMethodType.Get,
                    null, isString, useNewtonsoft
                });
                var result = await task;

                Assert.That(handler.RequestCount, Is.EqualTo(1));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
                return result;
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            }
        }

        [DataContract]
        public sealed class ResponsePayload
        {
            [DataMember(Name = "value")]
            public string Value { get; set; }
        }

        private sealed class TrackingStream : MemoryStream
        {
            public TrackingStream(string content) : base(Encoding.UTF8.GetBytes(content))
            {
            }

            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    IsDisposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class StreamResponseHandler : HttpMessageHandler
        {
            private readonly TrackingStream _stream;

            public StreamResponseHandler(TrackingStream stream)
            {
                _stream = stream;
            }

            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(_stream),
                    RequestMessage = request
                });
            }
        }
    }
}
