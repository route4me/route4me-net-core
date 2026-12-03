using System;
using System.IO;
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
    public class ContentCompatibilityTests
    {
        private const string ErrorJson = "{\"errors\":[\"invalid request\",\"forbidden operation\"]}";
        private const string ExpectedError = "invalid request; forbidden operation";

        [TestCase(ContentKind.String, TestName = "JsonPutSuccess_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "JsonPutSuccess_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "JsonPutSuccess_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "JsonPutSuccess_ConnectionContent")]
        public Task JsonPutSuccess(ContentKind kind)
        {
            return AssertJsonSuccess(kind, HttpStatusCode.OK);
        }

        [TestCase(ContentKind.String, TestName = "JsonPutCreated_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "JsonPutCreated_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "JsonPutCreated_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "JsonPutCreated_ConnectionContent")]
        public Task JsonPutCreated(ContentKind kind)
        {
            return AssertJsonSuccess(kind, HttpStatusCode.Created);
        }

        [TestCase(ContentKind.String, TestName = "JsonPutError_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "JsonPutError_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "JsonPutError_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "JsonPutError_ConnectionContent")]
        public async Task JsonPutError(ContentKind kind)
        {
            var response = await WithResponse(kind, HttpStatusCode.BadRequest, ErrorJson,
                HttpMethod.Put, SendJsonPut);

            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.EqualTo(ExpectedError));
        }

        [TestCase(ContentKind.String, TestName = "XmlDeleteSuccess_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "XmlDeleteSuccess_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "XmlDeleteSuccess_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "XmlDeleteSuccess_ConnectionContent")]
        public async Task XmlDeleteSuccess(ContentKind kind)
        {
            var response = await WithResponse(kind, HttpStatusCode.OK, "<deleted>true</deleted>",
                HttpMethod.Delete, SendXmlDelete);

            Assert.That(response.Item1, Is.EqualTo("<deleted>true</deleted>"));
            Assert.That(response.Item2, Is.Empty);
        }

        [TestCase(ContentKind.String, TestName = "XmlDeleteError_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "XmlDeleteError_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "XmlDeleteError_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "XmlDeleteError_ConnectionContent")]
        public async Task XmlDeleteError(ContentKind kind)
        {
            var response = await WithResponse(kind, HttpStatusCode.BadRequest, ErrorJson,
                HttpMethod.Delete, SendXmlDelete);

            Assert.That(response.Item1, Is.Empty);
            Assert.That(response.Item2, Is.EqualTo(ExpectedError));
        }

        [TestCase(ContentKind.String, TestName = "XmlDeleteAsyncSuccess_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "XmlDeleteAsyncSuccess_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "XmlDeleteAsyncSuccess_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "XmlDeleteAsyncSuccess_ConnectionContent")]
        public async Task XmlDeleteAsyncSuccess(ContentKind kind)
        {
            var response = await WithResponse(kind, HttpStatusCode.OK, "<deleted>true</deleted>",
                HttpMethod.Delete, SendXmlDeleteAsync);

            Assert.That(response.Item1, Is.EqualTo("<deleted>true</deleted>"));
            Assert.That(response.Item2, Is.Empty);
        }

        [TestCase(ContentKind.String, TestName = "XmlDeleteAsyncError_StringContent")]
        [TestCase(ContentKind.ByteArray, TestName = "XmlDeleteAsyncError_ByteArrayContent")]
        [TestCase(ContentKind.Stream, TestName = "XmlDeleteAsyncError_StreamContent")]
        [TestCase(ContentKind.Connection, TestName = "XmlDeleteAsyncError_ConnectionContent")]
        public async Task XmlDeleteAsyncError(ContentKind kind)
        {
            var response = await WithResponse(kind, HttpStatusCode.BadRequest, ErrorJson,
                HttpMethod.Delete, SendXmlDeleteAsync);

            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.EqualTo(ExpectedError));
        }

        private static async Task AssertJsonSuccess(ContentKind kind, HttpStatusCode status)
        {
            var response = await WithResponse(kind, status, "{\"value\":\"accepted\"}",
                HttpMethod.Put, SendJsonPut);

            Assert.That(response.Item1, Is.Not.Null);
            Assert.That(response.Item1.Value, Is.EqualTo("accepted"));
            Assert.That(response.Item2, Is.Empty);
        }

        private static Task<Tuple<ResponsePayload, string>> SendJsonPut(string url)
        {
            var result = new Route4MeManager("unused").GetJsonObjectFromAPI<ResponsePayload>(
                new GenericParameters(), url, HttpMethodType.Put, out var error);
            return Task.FromResult(Tuple.Create(result, error));
        }

        private static Task<Tuple<string, string>> SendXmlDelete(string url)
        {
            var method = typeof(Route4MeManager).GetMethod("GetXmlObjectFromAPI",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var arguments = new object[]
            {
                new GenericParameters(), url, HttpMethodType.Delete,
                new StringContent("<delete/>"), true, null
            };
            var result = (string)method.Invoke(new Route4MeManager("unused"), arguments);
            return Task.FromResult(Tuple.Create(result, (string)arguments[5]));
        }

        private static Task<Tuple<string, string>> SendXmlDeleteAsync(string url)
        {
            var method = typeof(Route4MeManager).GetMethod("GetXmlObjectFromAPIAsync",
                BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(typeof(string));
            return (Task<Tuple<string, string>>)method.Invoke(new Route4MeManager("unused"), new object[]
            {
                new GenericParameters(), url, HttpMethodType.Delete, new StringContent("<delete/>"), true
            });
        }

        private static async Task<Tuple<T, string>> WithResponse<T>(ContentKind kind,
            HttpStatusCode status, string body, HttpMethod expectedMethod,
            Func<string, Task<Tuple<T, string>>> send)
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            using (var content = CreateContent(kind, body))
            {
                var handler = new ContentResponseHandler(status, content);
                try
                {
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                    var response = await send($"https://{Guid.NewGuid():N}.invalid/content");

                    Assert.That(handler.RequestCount, Is.EqualTo(1));
                    Assert.That(handler.Method, Is.EqualTo(expectedMethod));
                    return response;
                }
                finally
                {
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                }
            }
        }

        private static HttpContent CreateContent(ContentKind kind, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            switch (kind)
            {
                case ContentKind.String:
                    return new StringContent(body, Encoding.UTF8, "application/json");
                case ContentKind.ByteArray:
                    return new ByteArrayContent(bytes);
                case ContentKind.Stream:
                    return new StreamContent(new MemoryStream(bytes));
                case ContentKind.Connection:
                    return new HttpConnectionResponseContent(bytes);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public enum ContentKind
        {
            String,
            ByteArray,
            Stream,
            Connection
        }

        [DataContract]
        public sealed class ResponsePayload
        {
            [DataMember(Name = "value")]
            public string Value { get; set; }
        }

        // This test double deliberately reproduces the former response-type-name heuristic.
        // It is not the framework's internal HttpConnectionResponseContent implementation.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }

        private sealed class ContentResponseHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly HttpContent _content;

            public ContentResponseHandler(HttpStatusCode status, HttpContent content)
            {
                _status = status;
                _content = content;
            }

            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                return Task.FromResult(new HttpResponseMessage(_status)
                {
                    Content = _content,
                    RequestMessage = request
                });
            }
        }
    }
}