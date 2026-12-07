# Replace a route schedule

This example changes an existing route's schedule. It requires an existing route ID, schedule UID, member ID and vehicle ID, following the [pinned PHP example](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/examples/RecurringRoutes/ReplaceRouteSchedule.php). It creates no setup records. The `--replace` flag explicitly opts into the mutation.

Set `ROUTE4ME_API_KEY` in your process environment. From the repository root:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- replace-route-schedule --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- replace-route-schedule --replace 'existing-route-id' 'existing-schedule-uid' 12345 'existing-vehicle-id'
```

The command calls synchronous `SchedulesManagerV5.ReplaceRouteSchedule` once, using `PUT /modules/api/v5.0/recurring-routes/route-schedules/replace/{route_id}`. Supply the route ID as raw text, without percent encoding: the example encodes it once as one path segment. Schedule and vehicle identifiers remain unchanged in the JSON body. The member ID must be a positive 64-bit integer. The body contains exactly `schedule_uid`, `member_id` and `vehicle_id`. This example selects an existing schedule; it does not send a new `schedule` definition or modify the SDK's request model.

The [pinned recurring-routes schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/recurring-routes.json) specifies PUT `/route-schedules/replace/{route_id}` and a nested `schedule` value containing JSON text. The [pinned PHP method](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/RecurringRoutes/Schedules.php#L386) documents the same string value and decodes the first record in a `data` array. This change preserves the .NET/PHP response envelope. It does not introduce support for a bare response object or claim that the schema's `/modules/webapi` server prefix, the SDK's `/modules/api` prefix and the historical path in #241 are interchangeable.

The synchronous response reader retains exact nested text in the existing additive `ScheduleJson` property from #361. Legacy arrays remain in `ScheduleData`; absent/null values remain null. `ScheduleJson` is read-only response data and is ignored by the SDK's outbound serializers. All public signatures and request fields are unchanged. The async replacement method keeps its previous behavior; an async example and coordinated response fix must wait for #332's HTTP-error handling and the shared schedule reader to be integrated.

Output is only the number of returned route-schedule records. It does not print identifiers, names, credentials, schedule content or raw errors, and it does not claim that scheduled copies were generated. Missing, null or empty result collections, malformed bodies and rejected requests report an unconfirmed result. A mutation may have taken effect before an unusable response is received: inspect the route schedule before deciding whether to retry.

This is a focused #241 example on #361's branch. Other pending list, preview, copies, configuration, destination and status examples retain their separate PRs. The route-datatable and deprecated route-list rows remain outside this example. The hosted workflow builds the exact runner and exercises the public method and linked example with an in-memory handler; it never executes the command against a live service.
