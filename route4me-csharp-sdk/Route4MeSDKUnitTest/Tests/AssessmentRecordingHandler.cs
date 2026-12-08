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
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public HttpMethod Method { get; private set; }
        public Uri Uri { get; private set; }
        public string ApiKey { get; private set; }
        public int Calls { get; private set; }
        public bool HasContent { get; private set; }
        public string Accept { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Method = request.Method;
            Uri = request.RequestUri;
            ApiKey = request.Headers.GetValues("x-api-key").Single();
            HasContent = request.Content != null;
            Accept = request.Headers.Accept.Single().MediaType;
            return Task.FromResult(new HttpResponseMessage(Status)
            {
                Content = new StringContent(Body, Encoding.UTF8, "application/json")
            });
        }
    }
}
