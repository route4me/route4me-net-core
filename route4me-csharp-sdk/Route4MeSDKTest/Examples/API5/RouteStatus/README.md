# Route status examples

These commands use the existing synchronous `RouteStatusManagerV5` methods and the `ROUTE4ME_API_KEY` environment variable. Each command sends one selected operation against the caller's existing route IDs. All three change route state, including rollback, which the SDK sends as GET. They do not create routes or run the other examples.

Run from the repository root after setting the API key in your environment:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- route-status --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- route-status rollback <existing-route-id>
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- route-status update <existing-route-id> <planned|started|paused|completed> <latitude> <longitude> <event-unix-seconds>
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- route-status planned <existing-route-id> [<existing-route-id> ...]
```

Replace the angle-bracket placeholders with your own values. Supply raw IDs, not URL-encoded IDs. Path IDs are encoded once; planned-route IDs are preserved in the JSON body. Coordinates use a decimal point and must be within latitude -90 to 90 and longitude -180 to 180. The update event timestamp is nonnegative Unix seconds supplied by the caller, including zero when intended.

| Command | SDK method | Request |
| --- | --- | --- |
| `rollback` | `RollbackRouteStatus` | GET `/modules/api/v5.0/route-status/{routeId}/rollback`, no body |
| `update` | `UpdateRouteStatus` | POST `/modules/api/v5.0/route-status/{routeId}`, JSON `status`, `lat`, `lng`, `event_timestamp` |
| `planned` | `UpdateRouteStatusAsPlanned` | POST `/modules/api/v5.0/route-status/planned`, JSON `route_ids` array |

The SDK uses `https://wh.route4me.com` for these endpoints. The service determines which status transitions and rollbacks are allowed. Output shows the returned route IDs, statuses, coordinates and raw Unix-second timestamps; it does not infer that every submitted route was updated from a partial response. Planned-response coordinates are nonnullable in the existing SDK model, so absent coordinates in that response appear as zero. Single-route response coordinates are nullable and appear as `unknown` when absent.

Exit code 0 means a usable typed response was received, 1 means a request or response failure, and 2 means invalid input or a missing API key. Help sends no request and needs no key. No asynchronous variant is added here.

The `route-status-example` GitHub Actions job builds the complete example runner without executing it, then invokes only these examples through an in-memory HTTP handler. Its 59 cases verify requests, typed output, explicit zero values, raw IDs, HTTP failures and invalid input without provider calls or live credentials.
