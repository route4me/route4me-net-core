# Vehicle track example

From the repository root, view help without making a request:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- vehicle-track --help
```

Provide your API key through `ROUTE4ME_API_KEY` using your normal secret-management setup. Substitute an existing vehicle ID and the desired date range:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- vehicle-track YOUR_VEHICLE_ID 2026-01-01 2026-01-02
```

The vehicle ID must contain only letters, digits, hyphens, or underscores. Both dates use `yyyy-MM-dd`, and start must not be later than end. The example calls `VehicleManagerV5.GetVehicleTrack` for `GET /api/v5.0/vehicles/{vehicle-id}/track`, passing `start` and `end` as query parameters. It prints the returned track points. It does not demonstrate a collection-level `/vehicles/track` endpoint, which this SDK method does not expose.

This explicit command runs only the vehicle-track example. Invalid arguments to this command or a missing key exit before a request. Exit codes are `0` for success or help, `1` for a failed request, and `2` for invalid configuration. The runner's existing behavior for no arguments or unrelated arguments is unchanged and may execute its configured example. Always include the exact command shown above.

Hosted checks build the example and invoke it only through an in-memory handler with dummy credentials.
