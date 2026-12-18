# Read existing Operational Assessment route data

`OperationalAssessmentRouteDataManager` uses an Operational Assessment API key in the `x-api-key` header. It reads existing routes; it does not create an analysis, optimize a route, or follow response links. Supply identifiers obtained from your own account. An analyzed-route ID and an optimized-route ID are different inputs.

All requests are GETs on `https://oa.route4me.com/api/v1/`:

| Methods (sync / async) | Resource | Returned JSON shape |
| --- | --- | --- |
| `GetActualRouteData` / `GetActualRouteDataAsync` | `route-data-proxy/actual/{analyzedRouteId}` | Flat actual-route object, including addresses, raw track and trip metrics |
| `GetCombinedRouteData` / `GetCombinedRouteDataAsync` | `route-data-proxy/combined/{analyzedRouteId}` | Complete object with both `data` and `metadata`; scenario keys inside `data.routes` remain unchanged |
| `GetRouteData` / `GetRouteDataAsync` | `route-data-proxy/{routeId}` | Flat optimized-route object, including addresses, parameters and other route fields |

Each method returns the complete `JObject`. Nested arrays, objects, unknown fields and explicit nulls are retained without mapping them to V4/V5 route models. ISO-looking strings remain strings. This is parsed JSON, not original response bytes or text: numbers use the usual Json.NET integer/floating-point representation, and formatting and exact floating-point text are not retained.

Pass raw, unencoded identifiers; the manager encodes each ID once as a path segment. Null, blank and dot-segment identifiers fail before transport. Async methods accept a cancellation token. Non-success HTTP responses throw `HttpRequestException`; malformed, empty, null or non-object JSON responses throw `JsonException`. A valid empty object remains an empty object. The manager owns its HTTP client and must be disposed.

## Callable examples

[RouteDataExample.cs](RouteDataExample.cs) provides three synchronous and three asynchronous helpers. Include that source file in an application referencing `Route4MeSDKLibrary`, then call it from an async method with your existing IDs:

```csharp
using System;
using Route4MeSDK.Examples;
using Route4MeSDKLibrary.Managers;

// analyzedRouteId and routeId are explicit inputs supplied by your application.
using (var manager = new OperationalAssessmentRouteDataManager(
    Environment.GetEnvironmentVariable("ROUTE4ME_OA_API_KEY")))
{
    int? actual = await RouteDataExample.ActualAddressCountAsync(manager, analyzedRouteId);
    int? scenarios = await RouteDataExample.CombinedScenarioCountAsync(manager, analyzedRouteId);
    int? optimized = await RouteDataExample.OptimizedAddressCountAsync(manager, routeId);

    Console.WriteLine(actual.HasValue ? $"Actual addresses: {actual.Value}" : "Actual addresses unavailable.");
    Console.WriteLine(scenarios.HasValue ? $"Route scenarios: {scenarios.Value}" : "Route scenarios unavailable.");
    Console.WriteLine(optimized.HasValue ? $"Optimized addresses: {optimized.Value}" : "Optimized addresses unavailable.");
}
```

The helpers print nothing and return only counts. A missing, null or differently shaped collection produces a null count; an explicitly empty collection produces zero. Counts describe only the returned document, not service completeness or optimization success. The synchronous helpers have the same names without `Async`. Do not log credentials, request URIs, route records or untrusted error text.

The existing example runner's default behavior is unchanged. Hosted offline tests compile this exact helper source and invoke both the synchronous and asynchronous SDK methods through an in-memory HTTP handler. They make no service requests.

## Public contract references

- Published reference: [actual route](https://route4me.github.io/route4me-api-docs/#actual-baseline-route), [optimized route](https://route4me.github.io/route4me-api-docs/#optimized-route), [combined route](https://route4me.github.io/route4me-api-docs/#routes-comparison). Each section documents the OA host and header authentication.
- JSON Schemas at `af8c169776ecf14fd9d565ba0ea411dcdae358a3`: [actual request](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/RD_proxy_actual_route_get.json), [actual response](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/RD_proxy_actual_route_get_response.json), [combined request](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/RD_proxy_combined_route_get.json), [combined response](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/RD_proxy_combined_route_get_response.json), [optimized request](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/RD_proxy_route_get.json).
- cURL response captures at `c96af7da7f3fbd11b71b84e172c10e32401d619c`: [actual](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Route%20Data%20Proxy/RD_proxy_actual_route_get_RESPONSE.json), [combined](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Route%20Data%20Proxy/RD_proxy_combined_route_get_RESPONSE.json), [optimized](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Route%20Data%20Proxy/RD_proxy_route_get_RESPONSE.json).

Some historical schema descriptions name the general API host, and the combined-response description repeats the actual-route path. The published operation sections and pinned cURL requests distinguish the three OA paths above. These source references establish the client contract; no live availability check is performed by the offline suite.
