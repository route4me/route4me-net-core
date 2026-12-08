using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Route4MeSDKUnitTest.Tests
{
    internal sealed class AssessmentRecordingHandler : HttpMessageHandler
    {
        public string Body { get; set; } = "{}";
        public HttpContent ResponseContent { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public HttpMethod Method { get; private set; }
        public Uri Uri { get; private set; }
        public string ApiKey { get; private set; }
        public string[] Accept { get; private set; }
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Method = request.Method;
            Uri = request.RequestUri;
            ApiKey = request.Headers.TryGetValues("x-api-key", out var keys) ? keys.Single() : null;
            Accept = request.Headers.Accept.Select(item => item.MediaType).ToArray();
            return Task.FromResult(new HttpResponseMessage(Status)
            {
                Content = ResponseContent ?? new StringContent(Body, Encoding.UTF8, "application/json")
            });
        }
    }
}
