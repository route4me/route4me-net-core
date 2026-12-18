# Look up copies of an existing scheduled route

Set `ROUTE4ME_API_KEY` in the process environment and explicitly select the synchronous command:

```sh
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedule-copies --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedule-copies <raw-route-id> <raw-schedule-uid> 2026-01-01
```

Supply existing route and schedule identifiers and a real route date in `YYYY-MM-DD` form. Identifiers are raw strings: they are passed unchanged in JSON, not URL encoded or interpreted as paths. Blank identifiers and command flags in their slots are rejected. The command has no `--async` mode. Help, invalid input and a missing key send no request; other example runner paths are unchanged.

`SchedulesManagerV5.GetRouteScheduleCopies` makes one read-only POST to `https://wh.route4me.com/modules/api/v5.0/recurring-routes/scheduled-routes/get-copies`. The JSON body contains exactly `route_id`, `schedule_id` and `route_date`; `schedule_id` carries the schedule UID. Authentication uses the bearer header. The operation retrieves already-created copies and does not create, replace or delete schedules or routes.

The response model contains `parent_route_id` and `scheduled_routes`, whose entries have `schedule_uid`, `child_route_id` and `route_date`. Output contains only the number of entries and the number with nonblank child-route identifiers. It prints no identifiers, dates, credentials, names or raw diagnostics. An empty collection yields zero counts; a missing/null collection, null entry or failed response yields a generic failure. Missing child-route identifiers are not invented. Exit codes are 0 for a read/help, 1 for request/response failure and 2 for invalid input or missing credentials.

The [pinned recurring-routes contract](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/recurring-routes.json) defines POST `/scheduled-routes/get-copies`, `ScheduledRouteGetCopiesRequest` and `ScheduledRouteGetCopies`, matching these body/result fields. Its older server prefix is `/modules/webapi`, while this example preserves the current .NET SDK's `/modules/api` endpoint. The [pinned PHP example](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/examples/RecurringRoutes/GetScheduledRoutesCopies.php) illustrates the same three inputs, but its method sends `schedule_uid`; this example deliberately follows the .NET model and schema's `schedule_id`. These differences and #241's historical `/api.v4/route.php` spelling are not asserted to be interchangeable.

Refs #241. This covers the copies row only, separately from list/update/preview examples and pending route configuration/destination lookups. It preserves all SDK interfaces and uses the existing synchronous HTTP error handling without depending on #332. Hosted tests invoke this exact source with an in-memory handler and build the runner without executing its other examples. They do not call the service or validate live endpoint availability.
