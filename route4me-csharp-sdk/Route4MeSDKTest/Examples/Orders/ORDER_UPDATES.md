# Read order updates

Set `ROUTE4ME_API_KEY` in the process environment using your normal secret-management mechanism. From the repository root, supply your last processed Unix timestamp in seconds:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- order-updates 1767225600
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- order-updates 1767225600 --async
```

The explicit `order-updates` command calls `Route4MeManager.GetOrdersUpdates`, or `GetOrdersUpdatesAsync` when `--async` is present. These existing methods issue `GET /api.v4/orders/changes.php` with `OrderUpdatesParameters.LastKnownTs` mapped to the `last_known_ts` query argument. The SDK supplies its existing authentication.

The timestamp is required and must be a nonnegative 64-bit integer. It is sent unchanged, including an explicitly supplied `0`; there is no default timestamp. Use the timestamp appropriate to your application's update history. The example makes one request and does not poll, advance a saved checkpoint, or create or change orders.

Output includes the returned count, order IDs and update timestamps. Custom data and request-error diagnostics are not printed. An empty `data` array is successful. Exit codes are 0 for success, 1 for a failed or unusable response, and 2 for invalid arguments or a missing key. `order-updates --help` prints usage without credentials or a request. Other example-runner arguments retain their existing behavior.

Issue #236 names the historical `/api.v4/order_updates.php` path. This example uses the endpoint shipped by the current SDK; it does not establish equivalence between those paths. The SDK changelog records `/api.v4/orders/changes.php` support in version 7.7.0.0.

The focused hosted tests link this example source and use an in-memory HTTP handler, with no live credentials or API calls.
