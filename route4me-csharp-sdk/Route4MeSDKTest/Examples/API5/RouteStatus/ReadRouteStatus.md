# Read a route's current status and history

Use the route ID returned by the SDK when the route was created. Both reads use the existing V5 route-status manager. The history example requests the previous 24 hours, in Unix seconds.

```csharp
using System;
using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;
using Route4MeSDKLibrary.Managers;

var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
var routeId = Environment.GetEnvironmentVariable("ROUTE4ME_ROUTE_ID");
if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(routeId))
    throw new InvalidOperationException("Set ROUTE4ME_API_KEY and ROUTE4ME_ROUTE_ID.");

var manager = new RouteStatusManagerV5(apiKey);
var current = await manager.GetRouteStatusAsync(routeId);
if (current.Item2 != null || string.IsNullOrWhiteSpace(current.Item1?.Status))
    throw new InvalidOperationException("Could not read the current route status.");
Console.WriteLine(current.Item1.Status);

var now = DateTimeOffset.UtcNow;
var query = new RouteStatusHistoryParameters
{
    RouteId = routeId,
    Start = now.AddDays(-1).ToUnixTimeSeconds(),
    End = now.ToUnixTimeSeconds(),
    OrderBy = "asc"
};
var history = await manager.GetRouteStatusHistoryAsync(query);
if (history.Item2 != null || history.Item1?.Data == null)
    throw new InvalidOperationException("Could not read the route status history.");
foreach (var entry in history.Item1.Data)
    Console.WriteLine(entry.Status);
```

An empty history array means the service returned no entries for the interval. Synchronous callers can use `manager.GetRouteStatus(routeId, out var error)` and `manager.GetRouteStatusHistory(query, out var historyError)` with the same inputs and response fields.
