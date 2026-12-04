# Check whether a route is a scheduled copy

Supply one raw route ID, without URL encoding. The lookup uses the existing V5 scheduled-routes/is-copy/{routeId} resource. A successful false result means the route is not a scheduled copy.

```csharp
using System;
using Route4MeSDKLibrary.Managers;

if (args.Length != 1 || string.IsNullOrWhiteSpace(args[0]) || args[0] == "." || args[0] == "..")
    throw new ArgumentException("Supply a route ID.");
var credential = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
if (string.IsNullOrWhiteSpace(credential))
    throw new InvalidOperationException("Set ROUTE4ME_API_KEY.");
var schedules = new SchedulesManagerV5(credential);
var check = await schedules.IsRouteScheduleCopiedAsync(Uri.EscapeDataString(args[0]));
if (check.Item2 != null || check.Item1 == null)
    throw new InvalidOperationException("Could not determine the copy status.");
Console.WriteLine(check.Item1.Status ? "Scheduled copy." : "Not a scheduled copy.");
```

Synchronous callers can use `IsRouteScheduleCopied(routeId, out var error)` and read `Status` after checking the error and result.
