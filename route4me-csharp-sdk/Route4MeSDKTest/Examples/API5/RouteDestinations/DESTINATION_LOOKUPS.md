# Read destinations by label or order

Set `ROUTE4ME_API_KEY` in your environment, then choose one lookup with an existing identifier:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- destination-lookup label <label-code>
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- destination-lookup label <label-code> --async
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- destination-lookup order <raw-order-uuid>
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- destination-lookup order <raw-order-uuid> --async
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- destination-lookup --help
```

Quote an argument when your shell requires it. Supply the original label or order identifier, not a URL or an already URL-encoded value. The label is passed unchanged to the SDK's query serializer. The order identifier is encoded once as a single path segment because the SDK appends it literally to the endpoint. Reserved command flags, blank values and order path-navigation segments `.`/`..` are rejected before sending a request.

| Command | Existing SDK methods | Actual request |
| --- | --- | --- |
| `label` | `GetDestinationByLabelCode` / `GetDestinationByLabelCodeAsync` | `GET https://wh.route4me.com/modules/api/v5.0/route-destinations/sorting?label_code=...` |
| `order` | `GetDestinationsByOrder` / `GetDestinationsByOrderAsync` | `GET https://wh.route4me.com/modules/api/v5.0/route-destinations/order/{order_uuid}` |

The label response is the SDK's root `SortingFilteringResource`, with fields such as `destination_id`, `destination_uuid` and `route_id`. The order response is a `RouteDestinationsByOrderResponse` with an `items` array; each destination's numeric identifier is `route_destination_id`. These are separate response shapes. See the source contracts for [label results](https://github.com/route4me/route4me-net-core/blob/8e08f8eb8253a8473cc7f340e1ea148041ed237a/route4me-csharp-sdk/Route4MeSDKLibrary/DataTypes/V5/RouteDestinations/SortingFilteringResource.cs) and [order results](https://github.com/route4me/route4me-net-core/blob/8e08f8eb8253a8473cc7f340e1ea148041ed237a/route4me-csharp-sdk/Route4MeSDKLibrary/DataTypes/V5/RouteDestinations/RouteDestinationsListResponse.cs).

Output reports only identifier presence for label lookup, or destination and identifier counts for order lookup. No raw identifiers, label values, addresses, driver names, tracking numbers, credentials or diagnostics are printed. Missing label fields are reported as absent; a nonnull response alone does not prove that a destination was found. An empty order array is a successful zero-result response. Missing/null arrays and null entries are treated as unusable responses instead of being reported as zero destinations.

Exit codes are `0` for a usable response or help, `1` for a failed/unusable response, and `2` for invalid inputs or missing credentials. Each command performs one selected read and creates, updates or deletes nothing. Other runner commands retain their existing behavior. Hosted tests invoke this exact example with in-memory transport and do not establish live service availability.

These examples cover only the two destination lookup operations in #241. The ticket's `/api.v5/route-destinations/sorting` spelling is not assumed equivalent to the SDK's actual `/modules/api/v5.0/` path. Route-list, route-table, status, schedule and custom-data rows remain separately tracked.
