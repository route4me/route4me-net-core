# Delete schedule items and read the returned associations

`SchedulesManagerV5.DeleteRouteScheduleItemsWithDetails` and `DeleteRouteScheduleItemsWithDetailsAsync` send the same DELETE request as the existing status-only methods and return the existing `RouteScheduleList` model. Both original methods and their return types remain unchanged. The typed result preserves `data[].route_id`, `schedule_uid`, `member_id` and `vehicle_id`.

The [pinned official schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/recurring-routes.json) declares `DELETE /route-schedules/{route_id}/items` with a `RouteScheduleList` 200 response. The [pinned Node client](https://github.com/route4me/route4me-nodejs-sdk/blob/16eea06670dda25fd48e630a18daf045b59c3d93/src/resources/schedules.js#L282) uses that envelope, and the [pinned PHP client](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/RecurringRoutes/Schedules.php#L358) reads its first `data` entry. The .NET methods retain the full array.

The existing .NET path is `https://wh.route4me.com/modules/api/v5.0/recurring-routes/route-schedules/{routeId}/items`, with bearer authentication and the existing empty JSON object body. PHP uses that host prefix; the schema documents `/modules/webapi/v5.0/recurring-routes`. This change does not establish alias equivalence or redirect requests.

This is a mutation: it asks the service to delete schedule items for the supplied route. There is no individual-item selector in this contract. The response's array length is the number of returned associations, not a verified count of removed items. A missing/null result or collection is unavailable; an empty array is distinct from that state. No deletion verification or additional request is performed.

To use the following top-level C# program in a console project referencing the SDK, set `ROUTE4ME_API_KEY` and pass exactly `--delete <raw-route-id>`. Supply an existing raw ID as one quoted argument when necessary. The program encodes it once, sends one operation and prints only a count. It rejects dot-navigation IDs, empty values, control characters and command flags in the ID position. The SDK methods retain ordinary literal path concatenation so existing caller encoding conventions are unchanged.

```csharp
using System;
using System.Linq;
using Route4MeSDKLibrary.Managers;

if (args.Length != 2 || args[0] != "--delete" || string.IsNullOrWhiteSpace(args[1]) ||
    args[1].StartsWith("--", StringComparison.Ordinal) || args[1] == "." || args[1] == ".." ||
    args[1].Any(char.IsControl))
    throw new ArgumentException("Supply --delete and an existing raw route ID.");
var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
if (string.IsNullOrWhiteSpace(key))
    throw new InvalidOperationException("Set ROUTE4ME_API_KEY.");
var manager = new SchedulesManagerV5(key);
var result = await manager.DeleteRouteScheduleItemsWithDetailsAsync(Uri.EscapeDataString(args[1]));
if (result.Item2 != null || result.Item1?.Data == null || result.Item1.Data.Any(item => item == null))
    throw new InvalidOperationException("The deletion response did not provide schedule details.");
Console.WriteLine("Route-schedule associations returned: " + result.Item1.Data.Length);
```

Synchronous callers use `DeleteRouteScheduleItemsWithDetails(routeId, out var error)` and check the error, response and `Data` in the same way. Names, IDs, credentials and raw response diagnostics are not printed. The existing status-only `delete-items` example in PR #336 remains separate; use it when only the historical acknowledgment contract is wanted.

This change is based on PR #332's V5 write transport fix so HTTP failures cannot return a success-shaped typed result. It does not duplicate that transport implementation. Hosted tests compile this exact snippet without executing it and exercise both public typed methods with in-memory HTTP handlers. No live deletion is used for validation.
