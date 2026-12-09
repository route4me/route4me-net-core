# Assign a profile to an order group

`OrderManagerV5.AssignOptimizationProfileToOrderGroup` and its asynchronous counterpart assign a caller-selected optimization profile to an existing order group. They send one POST to:

`https://wh.route4me.com/modules/api/v5.0/orders/aggregation/assign-optimization-profile`

The bearer credential is carried only in the authorization header. The JSON body has exactly two string fields: `group_id` and `optimization_profile_id`. Supply both IDs explicitly. Their content is not converted to numbers, trimmed or placed in the URL.

## Callable example

[OrderGroupProfileExample.cs](OrderGroupProfileExample.cs) is compiled with the example project and called directly by the offline tests. It runs only when invoked; the existing example runner is unchanged. Include that file in your application and call `Assign` or `AssignAsync` with IDs already selected by your application:

```csharp
var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
var result = await Route4MeSDK.Examples.OrderGroupProfileExample.AssignAsync(
    key, groupId, optimizationProfileId, cancellationToken);
Console.WriteLine(result.Item2 == null ? "Response received." : "Request failed.");
```

The synchronous equivalent returns text and an `out ResultResponse`. Neither example prints credentials, identifiers, response content or server errors. Do not call both examples for the same intended write merely to compare them.

## Result and request behavior

Successful HTTP responses return the complete decoded text, including empty text, JSON, or plain text. Decoding follows `HttpContent.ReadAsStringAsync` charset and BOM handling. JSON is not parsed or reserialized; unknown fields and numeric text remain intact. A JSON `status: false` is preserved as response text, not converted into a transport failure. No uniform application-level success schema is established by the published clients.

Fully buffered HTTP failures and redirects return null text with `ResultResponse.Status = false`, the HTTP status in `Code`, and a fixed diagnostic in `Messages["Error"]`. Validation, cancellation and transport failures use code zero, including failures while buffering an HTTP error response. Response bodies and request URLs are not included in those diagnostics.

The operation bypasses SDK retry/circuit-breaker policies and does not follow redirects. The default transport is shared without stored credentials or cookies. Each request carries its own bearer header and uses the current `Route4MeConfig.HttpTimeout` across sending and body download; the async overload also accepts cancellation. A configured `HttpMessageHandlerFactory` retains its per-client ownership contract. Custom handlers remain responsible for their own behavior. Cancellation or a transport failure does not establish whether the server applied the assignment, so the SDK does not replay it.

## Published contracts

- [Python assignment and its exact JSON body](https://github.com/route4me/route4me-python-sdk/blob/cdeb8ba5881040325c586b1ab9290ef3486887af/route4me/orders_group.py#L77), with [V5 bearer transport](https://github.com/route4me/route4me-python-sdk/blob/cdeb8ba5881040325c586b1ab9290ef3486887af/route4me/api.py#L293).
- [Java assignment](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/main/java/com/route4me/sdk/services/optimizationprofile/OptimizationProfileManager.java#L193) and its [bearer/body request fixture](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/test/java/com/route4me/sdk/services/optimizationprofile/OptimizationProfileManagerTest.java#L146).
- [Go raw response contract](https://github.com/route4me/route4me-go-sdk/blob/a67f695d44950f97705fb662a24469b83b102dd8/orders/group_profile.go#L8). Its query authentication is not used here.

This operation is separate from [reading order groups](ORDER_GROUPS.md) and does not create an optimization. It addresses only the profile-assignment row of #180. The existing grouping fixture remains unchanged; the hosted workflow additionally runs 26 named in-memory assignment cases and compiles the callable example. No provider calls are part of that verification.
