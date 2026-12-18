# List account activities

This example reads one page of up to 20 activities. Pass a route ID to limit the page to that route. It prints the page count and the reported total.

```csharp
using System;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Activities;

if (args.Length > 1 || (args.Length == 1 && string.IsNullOrWhiteSpace(args[0])))
    throw new ArgumentException("Supply at most one route ID.");
var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
if (string.IsNullOrWhiteSpace(key))
    throw new InvalidOperationException("Set ROUTE4ME_API_KEY.");

var manager = new ActivityFeedManagerV5(key);
var query = new ActivityFeedQuery { Limit = 20, RouteId = args.Length == 1 ? args[0] : null };
var result = await manager.GetActivitiesAsync(query);
if (result.Item2 != null || result.Item1?.Results == null)
    throw new InvalidOperationException("The activity page is unavailable.");
Console.WriteLine($"Returned {result.Item1.Results.Length} activities. Total: {result.Item1.Total?.ToString() ?? "unknown"}.");
```

Synchronous callers can use `GetActivities(query, out var error)`. Pass a null query to use the service defaults. To request another page, set `Offset` on the query.
