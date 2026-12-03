# Read vehicle locations

Set `ROUTE4ME_API_KEY` in the process environment using your normal secret-management mechanism. Supply the IDs of existing vehicles. From the repository root, run:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- vehicle-locations "vehicle-id"
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- vehicle-locations "first-vehicle-id" "second-vehicle-id" --async
```

The explicit `vehicle-locations` command calls the `string[]` overload of `VehicleManagerV5.GetVehicleLocations`, or `GetVehicleLocationsAsync` with trailing `--async`. It sends a bodyless GET to `https://wh.route4me.com/modules/api/v5.0/vehicles/location`, passing each vehicle ID as an `ids[]` query value. The SDK supplies V5 bearer authentication. IDs are preserved as supplied; the two command flags `--help` and `--async` cannot be vehicle IDs.

The command reads existing locations and does not create or change vehicles or tracking data. Output includes the returned count and each typed result's vehicle ID, latitude, longitude and activity timestamp. Missing coordinates or timestamps display as `unknown`; explicit zero values display as zero. Numbers use a decimal point regardless of the current culture. Empty results are successful.

Exit codes are 0 for success, 1 for request failure, and 2 for invalid input or missing credentials. `vehicle-locations --help` needs no key and sends no request. Failures print a generic message without raw response diagnostics. Other example commands retain their existing behavior.

Issue #232 also lists `/api.v4/vehicle_location.php`. This example covers the existing V5 SDK methods and their actual request path. Equivalence to that V4 path has not been established.

The focused hosted fixture links this example source and invokes it using synthetic HTTP responses, without live API requests or credentials.
