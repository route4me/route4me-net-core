# Read order groups

`OrderManagerV5.GetOrderGroups(filters, out error)` and `GetOrderGroupsAsync(filters)` perform a read-only POST to `https://wh.route4me.com/modules/api/v5.0/orders/aggregation/combined` with bearer authentication. They do not create an optimization or assign a profile. The historical `/api.v4/order_group.php` label in #204 is not this resource.

`OrderGroupFilters` supplies `ScheduledForRange` (YYYY-MM-DD strings) and `Statuses` (numeric codes), serialized as `{"filters":{"scheduled_for_range":[...],"statuses":[...]}}`. Both arrays must be supplied; valid dates, numeric values, duplicates, order and empty arrays are retained. No defaults, date reordering or status enum are invented. The manager snapshots the arrays and leaves service-specific range/status validation to the server. The narrower command below requires an ordered pair of dates and at least one numeric status.

The result is a `JObject`, retaining the response envelope and unknown nested fields. The known collection is `response["data"]["items"]`; missing or null `data`/`items` is preserved, not converted to an empty array. A supplied non-null `data` must be an object and `items` an array. Non-object roots (including JSON null), malformed JSON, duplicate properties and trailing content produce a response-reading `ResultResponse` error. ISO-looking strings remain strings. Numeric tokens use Newtonsoft.Json's normal integer/double behavior; exact numeric spelling, whitespace and arbitrary floating-point precision are not promised. No group-item DTO or application-level error schema is inferred.

Set `ROUTE4ME_API_KEY` in the environment, then invoke the explicit example from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- order-groups --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- order-groups 2026-01-01 2026-01-31 15 --async
```

Choose dates and numeric statuses appropriate to your account; the [official Python constants](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/constants.py) list numeric order statuses. Omitting `--async` selects the synchronous method. The command makes one lookup and prints only the count of returned object entries. Missing/null items, non-object entries, HTTP failures or malformed replies are unavailable; an empty array prints zero. It does not print group IDs, values, profiles, records, credentials or raw diagnostics, and it does not execute other examples. A usable response is not a claim that all account orders were returned.

Sources: the [public Python grouping operation](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/orders_group.py), [V5 bearer transport](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/api.py), [official example field usage](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/examples/orders_group/get_orders_groups.py), and [cURL filter body](https://github.com/route4me/route4me-curl/blob/643121fcc1fec191296281da8d972f9c5e432346/API_5/Linux/Orders/get_order_groups_data.json). The public orders OpenAPI does not yet describe this aggregation operation. Python's synthetic error fixtures are not presented as a service error schema.

This addition depends on #332 for POST status/error handling across content implementations. It uses that transport's existing request/response lifetime and error conventions; it adds no response-owner disposal repair. #354's custom-field resource and #280's order-history query correction are independent. Hosted tests use in-memory responses and compile the exact example; no service calls are made by CI.
