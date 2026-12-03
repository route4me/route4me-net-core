using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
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
    public class RequestErrorFallbackTests
    {
        private const string ReasonPhrase = "Upstream failure";
        private const string RequestBody = "{\"synthetic_id\":17}";

        [TestCase("JsonSync", "MissingRequest")]
        [TestCase("JsonSync", "MissingContent")]
        [TestCase("JsonSync", "WithContent")]
        [TestCase("JsonAsync", "MissingRequest")]
        [TestCase("JsonAsync", "MissingContent")]
        [TestCase("JsonAsync", "WithContent")]
        [TestCase("XmlSync", "MissingRequest")]
        [TestCase("XmlSync", "MissingContent")]
        [TestCase("XmlSync", "WithContent")]
        [TestCase("XmlAsync", "MissingRequest")]
        [TestCase("XmlAsync", "MissingContent")]
        [TestCase("XmlAsync", "WithContent")]
        public async Task MalformedErrorPreservesReasonAndOptionalRequestBody(string helper, string requestShape)
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            using (var handler = new MalformedErrorHandler(requestShape))
            {
                try
                {
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                    var result = await InvokeHelper(helper, $"https://{Guid.NewGuid():N}.invalid/request");

                    Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                    Assert.That(result.Item1, Is.Null.Or.Empty);
                    if (requestShape == "WithContent")
                    {
                        Assert.That(result.Item2, Is.EqualTo(
                            $"{ReasonPhrase}; Request content: {Environment.NewLine} {RequestBody}"));
                    }
                    else
                    {
                        Assert.That(result.Item2, Is.EqualTo(ReasonPhrase));
                    }
                }
                finally
                {
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                }
            }
        }

        private static async Task<Tuple<string, string>> InvokeHelper(string helper, string url)
        {
            var manager = new Route4MeManager("unused");
            var methods = typeof(Route4MeManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic);
            var parameters = new GenericParameters();

            switch (helper)
            {
                case "JsonSync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetJsonObjectFromAPI" &&
                            candidate.GetParameters().Length == 7).MakeGenericMethod(typeof(string));
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false, false, null };
                        var result = (string)method.Invoke(manager, arguments);
                        return Tuple.Create(result, (string)arguments[6]);
                    }
                case "JsonAsync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetJsonObjectFromAPIAsync" &&
                            candidate.GetParameters().Length == 6).MakeGenericMethod(typeof(string));
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false, false };
                        return await (Task<Tuple<string, string>>)method.Invoke(manager, arguments);
                    }
                case "XmlSync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetXmlObjectFromAPI" &&
                            candidate.GetParameters().Length == 6);
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false, null };
                        var result = (string)method.Invoke(manager, arguments);
                        return Tuple.Create(result, (string)arguments[5]);
                    }
                case "XmlAsync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetXmlObjectFromAPIAsync" &&
                            candidate.GetParameters().Length == 5).MakeGenericMethod(typeof(string));
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false };
                        return await (Task<Tuple<string, string>>)method.Invoke(manager, arguments);
                    }
                default:
                    throw new ArgumentException("Unknown request helper", nameof(helper));
            }
        }

        private sealed class MalformedErrorHandler : HttpMessageHandler
        {
            private readonly string _requestShape;
            private HttpRequestMessage _responseRequest;

            public MalformedErrorHandler(string requestShape)
            {
                _requestShape = requestShape;
            }

            public HttpMethod Method { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                if (_requestShape == "MissingRequest")
                {
                    // HttpClient supplies the original request when the response omits it.
                    // Keep that request bodyless so its fallback must preserve the server reason.
                    request.Content?.Dispose();
                    request.Content = null;
                }
                else
                {
                    // A redirected response may point to a different, bodyless request.
                    _responseRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri, "/redirected"));
                    if (_requestShape == "WithContent")
                        _responseRequest.Content = new StringContent(RequestBody);
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
                {
                    ReasonPhrase = ReasonPhrase,
                    RequestMessage = _responseRequest,
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("<malformed>")))
                });
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _responseRequest?.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
