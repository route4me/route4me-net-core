using System.Collections;
using System.Net;
using System.Reflection;
using System.Web;
using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;

namespace Route4Me.AddressSearchBenchmarks;

internal sealed class SearchTransport
{
    // All callers in this standalone consumer run sequentially, in a fresh process.
    internal static readonly SearchTransport Instance = new();
    private readonly Route4MeManager manager;
    private SearchInput current;
    internal int Requests { get; private set; }
    internal Uri LastRequest { get; private set; }

    private SearchTransport()
    {
        var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager", true);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var clients = (IDictionary)holder.GetField("HttpClientWrappers", flags).GetValue(null);
        var sync = holder.GetField("SyncRoot", flags).GetValue(null);
        lock (sync)
        {
            if (clients.Count != 0 || Route4MeConfig.HttpMessageHandlerFactory != null)
                throw new InvalidOperationException("A fresh consumer process with no existing HTTP clients is required.");
            Route4MeConfig.HttpMessageHandlerFactory = () => new Handler(this);
        }
        manager = new Route4MeManager(string.Empty);
    }

    internal SearchAddressBookLocationResponse Search(SearchInput input, out List<AddressBookContact> contacts, out string error)
    {
        current = input;
        return manager.SearchAddressBookLocation(input.Parameters, out contacts, out error);
    }

    internal Task<Tuple<SearchAddressBookLocationResponse, List<AddressBookContact>, string>> SearchAsync(SearchInput input)
    {
        current = input;
        return manager.SearchAddressBookLocationAsync(input.Parameters);
    }

    internal void CheckRequest(int before, SearchInput input)
    {
        var query = HttpUtility.ParseQueryString(LastRequest.Query);
        if (Requests != before + 1 || query["fields"] != input.Parameters.Fields || query["api_key"] != null)
            throw new InvalidOperationException("Expected one offline search for the selected fields.");
    }

    internal void ReleaseFixture()
    {
        current = null;
        LastRequest = null;
    }

    private sealed class Handler : HttpMessageHandler
    {
        private readonly SearchTransport owner;
        internal Handler(SearchTransport owner) => this.owner = owner;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.Method != HttpMethod.Get || request.RequestUri.GetLeftPart(UriPartial.Path) != R4MEInfrastructureSettings.AddressBook ||
                request.Headers.Authorization != null)
                throw new InvalidOperationException("Unexpected request to the synthetic address book handler.");

            owner.Requests++;
            owner.LastRequest = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new MemoryStream(owner.current.Bytes, writable: false))
            });
        }
    }
}
