# Read route table configuration

Use `GetRouteDataTableConfigAsync` to read the configuration for the standard route table. Use `GetRouteDataTableFallbackConfigAsync` for the fallback table. Both calls are read-only.

```csharp
using System;
using Route4MeSDKLibrary.Managers;

var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Set ROUTE4ME_API_KEY.");

var routes = new RouteManagerV5(key);
var standard = await routes.GetRouteDataTableConfigAsync();
var fallback = await routes.GetRouteDataTableFallbackConfigAsync();

foreach (var result in new[] { standard, fallback })
{
    if (result.Item2 != null || result.Item1 == null)
        throw new InvalidOperationException("Could not read route table configuration.");

    var fields = result.Item1.ApiCapabilities?.SortableFields;
    if (fields != null) Console.WriteLine(string.Join(", ", fields));
    var partial = result.Item1.ApiPreferences?.PartialLoad;
    Console.WriteLine(partial.HasValue ? $"Partial loading: {partial.Value}" : "Partial loading unspecified");
}
```

For synchronous calls, use `GetRouteDataTableConfig(out var error)` or `GetRouteDataTableFallbackConfig(out var error)`. The SDK sends GET to `/modules/api/v5.0/routes/datatable/config` and `/modules/api/v5.0/routes/fallback/datatable/config`, respectively.
