# Read V5 avoidance zones

`AvoidanceZoneManagerV5.GetAvoidanceZones(query, out error)` and `GetAvoidanceZonesAsync(query)` read `GET https://wh.route4me.com/modules/api/v5.0/avoidance` using the bearer header. This is the separate V5 collection operation; existing V4 methods and their string member IDs are unchanged.

`AvoidanceZonesQuery` has three optional numeric filters: `PositionLatitude` maps to `position_lat`, `PositionLongitude` to `position_lng`, and `Distance` to `distance`. A null query or null property omits the corresponding filter. Explicit zero is sent, and formatting uses a decimal point regardless of the current culture. Both manager methods reject NaN and infinity before transport with ArgumentOutOfRangeException; ParamName identifies the filter property. All finite values are retained without additional bounds, and the service validates the area. The pinned schema declares an omitted distance default of 1000 but does not state its units; the SDK does not insert that default or assume a unit.

The response uses `AvoidanceZonesResponse.Results`, containing territory ID/name/color strings, a nullable 64-bit integer member ID, and the existing `Territory` geometry (`Type` plus `string[] Data`). Missing member IDs remain distinct from zero. Coordinate and radius strings in returned geometry are retained as strings. Check the returned error and collection before consuming records: an omitted/null collection differs from an empty array.

The explicit example reads once and prints only a count. Set `ROUTE4ME_API_KEY` in the environment, then run from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- avoidance-zones-v5 --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- avoidance-zones-v5 --position-lat 0 --position-lng 0 --distance 1000 --async
```

Without filter options, the command omits all three query filters and the service applies its own defaults. All numeric options accept finite numbers using invariant syntax. `--async` selects the asynchronous method. Unknown/duplicate options, missing values and a missing key fail before a request. The example prints no zone names, identifiers, geometry, credentials or raw errors; a missing/null collection or a null row is reported as unavailable, and an empty array prints a count of zero. It does not execute other examples or modify zones when this command is selected.

Contract sources: [pinned official OpenAPI](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/avoidance-zones.json) and [pinned cURL response envelope](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/API_5/Windows/AvoidanceZones/get_avoidance_zones_RESPONSE.json). Hosted validation builds the real example runner and uses in-memory handlers to check request, response, error, output and response-owner disposal behavior. No live service calls are used for validation.
