# Read address clusters with a JSON body

`AddressBookClusteringExample.RunAsync(precision, asynchronous)` demonstrates the existing `AddressBookContactsManagerV5.GetAddressBookContactsClustering(AddressBookParametersClusteringBodyRequest, ...)` overload and its asynchronous counterpart. It performs one read-only POST to `https://wh.route4me.com/modules/api/v5.0/address-book/addresses/index/clustering`, authenticates with a bearer header, and sends only `{"clustering":{"precision":N}}`. It creates no job or contact. The integer precision must be supplied explicitly, from 1 through 12; no default, search filter, display selection or pagination is invented.

The example is compiled with the existing example project. It does not change that project's default runner. To invoke it deliberately, replace the runner's `Main` in your own checkout with the following entry point, keeping the example source in the project:

```csharp
private static async System.Threading.Tasks.Task<int> Main(string[] args)
{
    if (args.Length < 1 || args.Length > 2 ||
        !int.TryParse(args[0], System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var precision) ||
        (args.Length == 2 && args[1] != "--async"))
    {
        Console.WriteLine("Usage: <precision 1-12> [--async]");
        return 2;
    }
    return await Route4MeSDK.Examples.AddressBookClusteringExample.RunAsync(
        precision, args.Length == 2);
}
```

Set `ROUTE4ME_API_KEY` privately in the process environment, then supply the precision as the first application argument. Supply `--async` only to select the asynchronous method. Do not put a key in arguments or URLs. No credentials are needed for the offline tests.

Successful output is only `Returned cluster entries: N`. An empty cluster array produces zero; missing/null clusters, null entries, HTTP failures and response-reading failures produce a generic unavailable message and exit code 1. Invalid precision or a missing key returns 2 before any request. The count describes returned array entries, not all contacts or a completeness guarantee. No coordinates, geohashes, filters, identifiers, raw replies or diagnostics are printed.

The published schema describes flat `geohash`, `lat`, `lng` and `bbox` fields in each cluster. `ClusterItem` now retains these through the additive `GeoHash`, nullable `Lat`/`Lng` and `BoundaryBox` properties. Missing or null coordinates stay null; an explicit zero stays zero. Existing nested `Cluster` data remains independent, including when both forms occur together; no precedence or fallback is invented. Unset new fields are omitted by DataContract and both existing Newtonsoft serialization paths, preserving nested-only output. `total` and `address_count` remain unchanged. Unknown fields still follow the SDK's existing typed-model behavior, and no general response or ownership changes are included.

The exact production path and bearer authentication are established by the [official Python client](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/address_book_v5.py), its [endpoint constants](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/api_endpoints.py) and [V5 transport](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/api.py). The [published address-book schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/address-book.json) supplies the clustering body, precision bounds and response fields; its top-level server/path composition differs from the client, so it is not evidence of an endpoint alias. No historical `/address-book/addresses/cluster` alias or live availability is claimed.

This is only the POST-clustering example row of #229. The GET-clustering example in #350 remains independent. The draft relies on #332 for HTTP failure handling across POST content types, particularly the asynchronous caller. Do not merge into that dependency branch: retarget and rerun hosted checks after #332 lands on master. The remaining #229 operations stay open.
