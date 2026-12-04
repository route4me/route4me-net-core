# Read an existing route's schedule preview

Set `ROUTE4ME_API_KEY` in your process environment, then explicitly select this command:

```sh
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedule-preview --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedule-preview <raw-route-id> 2026-01-01 2026-01-31
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedule-preview <raw-route-id> 2026-01-01 2026-01-31 --async
```

Supply an existing route ID and real calendar dates in `YYYY-MM-DD` form, with start no later than end. The ID is raw input, not an already encoded URL segment; the example encodes it once. It accepts opaque identifiers (including dots) while rejecting standalone `.`/`..` and command flags in the ID slot. Help, invalid arguments and a missing key send no request. Other runner paths are unchanged.

The command invokes `SchedulesManagerV5.GetRouteSchedulePreview` or `GetRouteSchedulePreviewAsync` once. The actual request is GET `https://wh.route4me.com/modules/api/v5.0/recurring-routes/route-schedules/{route_id}/preview`, with `start` and `end` query fields and bearer authentication. It creates, replaces and deletes nothing.

The SDK's [declared response](https://github.com/route4me/route4me-net-core/blob/8e08f8eb8253a8473cc7f340e1ea148041ed237a/route4me-csharp-sdk/Route4MeSDKLibrary/DataTypes/V5/Schedules/RouteSchedulePreview.cs) has a root `version` and `dates` array containing `date`, `scheduled`, `created` and `excluded`. The example prints only entry and flag counts, not dates, route IDs, names, credentials or raw diagnostics. Flag counts are independent and can overlap; omitted Boolean fields retain the SDK model's false default. Empty arrays produce zero counts; absent/null arrays, null entries and failed requests produce a generic failure. Exit codes are 0 for a read/help, 1 for a request or response failure and 2 for invalid input or missing credentials.

The [pinned PHP example](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/examples/RecurringRoutes/GetRouteSchedulePreview.php) and its [method](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/RecurringRoutes/Schedules.php#L410) corroborate the preview suffix and date arguments. This demonstrates the current .NET SDK contract; it does not establish equivalence to #241's historical `/api.v4/route.php` spelling or to `/modules/webapi` in the older recurring-routes schema.

Refs #241. This covers the preview row only, independently of the schedule list/update examples and route configuration/destination lookup PRs. Get-schedule, replace-schedule, copies and route-datatable examples remain separate. Hosted tests invoke this exact source with an in-memory handler, and build the runner without executing its other examples. They do not use live keys or call the service.
