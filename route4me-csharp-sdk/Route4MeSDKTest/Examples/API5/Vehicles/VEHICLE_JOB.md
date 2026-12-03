# Vehicle job status example

From the repository root, view help without making a request:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- vehicle-job --help
```

Provide your API key through `ROUTE4ME_API_KEY` using your normal secret-management setup. Substitute the ID of an existing vehicle job:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- vehicle-job YOUR_JOB_ID
```

The example accepts a single job ID containing letters, digits, hyphens, or underscores and calls `VehicleManagerV5.GetVehicleJobStatus`. That method uses the V5 `/vehicles/job-tracker/status/{job-id}` endpoint. The example does not create a job or poll repeatedly, and does not demonstrate the legacy `/api.v4/vehicle_job.php` endpoint.

This explicit command runs only the vehicle-job example. Invalid arguments to this command or a missing key exit before a request. Exit codes are `0` for a returned status or help, `1` for a failed request, and `2` for invalid configuration. The displayed status is the SDK response's boolean `Status` value. The runner's existing behavior for no arguments or unrelated arguments is unchanged and may execute its configured example. Always include the exact command shown above.

Hosted checks build the example and invoke it only through an in-memory handler with dummy credentials.
