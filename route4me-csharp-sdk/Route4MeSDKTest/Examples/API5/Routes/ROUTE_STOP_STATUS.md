# Update route-stop status

The SDK already exposes `RouteStatusManagerV5.SetRouteStopStatus` and `SetRouteStopStatusAsync`, also available through `Route4MeManagerV5`. `RouteStopStatusExample.SetStatus` is a compiled example of the synchronous operation. It requires caller-selected, positive destination IDs and one of the public `RouteStopStatus` values: `Skipped`, `Completed`, `Failed`, or `Empty`.

Set `ROUTE4ME_API_KEY` in your environment. Call the example from a C# entrypoint:

```csharp
bool acknowledged = RouteStopStatusExample.SetStatus(destinationIds, selectedStatus);
Console.WriteLine(acknowledged
    ? "The SDK acknowledged the route-stop status request."
    : "The request was not acknowledged.");
```

For a runnable invocation in this repository, replace the body of `Route4MeSDKTest/Program.cs`'s `Main` with the following, and add `using System.Globalization;` and `using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;`. Its existing `using Route4MeSDK.Examples;` imports the example. This opts into one operation instead of running the other examples:

```csharp
if (args.Length < 2)
    throw new ArgumentException("Supply a status followed by one or more existing destination IDs.");
var selectedStatus = Enum.Parse<RouteStopStatus>(args[0]);
var destinationIds = new long[args.Length - 1];
for (int i = 1; i < args.Length; i++)
    destinationIds[i - 1] = long.Parse(args[i], CultureInfo.InvariantCulture);
bool acknowledged = RouteStopStatusExample.SetStatus(destinationIds, selectedStatus);
Console.WriteLine(acknowledged
    ? "The SDK acknowledged the route-stop status request."
    : "The request was not acknowledged.");
Environment.ExitCode = acknowledged ? 0 : 1;
```

From the repository root, select your intended status and replace the ID placeholders with existing destination IDs:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- Completed <destination-id> [<destination-id> ...]
```

This modifies existing stops. It does not create a route, select stops automatically, or make a follow-up request. Invalid IDs, an undefined enum value, and missing credentials are rejected before transport. The example does not log credentials or raw response diagnostics.

The existing manager sends `POST /modules/api/v5.0/route-stop-status` with bearer authentication and JSON containing `destination_ids` and `status`. The `/modules` prefix comes from the SDK's configured V5 base URL. The public methods and request model remain unchanged.

The returned boolean is only the SDK's acknowledgment. For platform connection content, the SDK can derive `StatusResponse.Status` from HTTP success, overriding a JSON `status` field. Neither a successful HTTP status nor this example's return value proves that every requested stop changed. Verify resulting stop state separately if your application needs that guarantee. The example uses the synchronous method while the separate asynchronous write error-handling correction in PR #332 is pending.
