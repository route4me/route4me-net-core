# Recurring-route schedule operations

Set `ROUTE4ME_API_KEY` in your environment. From the repository root, invoke an individual command:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- schedules --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- schedules list
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- schedules list 2 15 --async
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- schedules update YOUR_SCHEDULE_UID schedule-update.json
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- schedules update-route YOUR_ROUTE_ID route-schedule-update.json
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- schedules delete-items YOUR_ROUTE_ID
```

Listing supports the optional trailing `--async`. Write commands use the synchronous methods and reject `--async` until the separate async HTTP-error fix in PR #332 is available. The update commands modify existing data. `delete-items` requests deletion of the items of the explicitly supplied route schedule; the SDK method has no selector for individual item IDs. The examples do not create schedules, routes, members, or optimizations. They send one request and do not automatically advance through pages. Supply raw IDs; the command encodes them once as path segments.

## Update a schedule

Create `schedule-update.json` with your intended fields, for example:

```json
{
  "name": "Weekday deliveries",
  "advance_schedule_interval_days": 1
}
```

The command calls `SchedulesManagerV5.UpdateSchedule`. Supply the schedule UID only as the command argument, omitting `schedule_uid` from the file. Each invocation deserializes a fresh `Schedule`; it does not pass a previously fetched object to the synchronous method, which clears `ScheduleUid` in existing SDK versions. The separate fix in PR #310 addresses that SDK mutation.

## Update a route schedule

Create `route-schedule-update.json` with your intended association fields, for example:

```json
{
  "schedule_uid": "YOUR_SCHEDULE_UID",
  "member_id": 123,
  "vehicle_id": "YOUR_VEHICLE_ID"
}
```

Replace the values with existing records. The command calls `UpdateRouteSchedule`. An optional `route_id` in the file must match the command argument. No field value is inferred from your account.

Both update files must be nonempty JSON objects using fields supported by the SDK's `Schedule` or `RouteSchedule` model. Unknown fields, duplicate members, trailing JSON, and values that the SDK would omit or coerce are rejected before sending. For example, use a JSON number for a member ID, not a quoted number. Explicit null fields that the SDK omits are rejected; these examples do not demonstrate clearing a field with null. The command compares the typed request's SDK serialization with the supplied JSON. Nested schedule data and date-like strings are preserved when reading the file.

## Delete items and list route schedules

`delete-items` calls `DeleteRouteScheduleItems` and checks the returned `StatusResponse.Status`. The SDK can populate that property from the HTTP success status for platform connection content, overriding a JSON `status` field. The command therefore reports the API's acknowledgment of the request, not verified removal or a readback of an updated association. `list` calls `GetRouteSchedulesList`; supplying positive page and per-page values calls `GetRouteScheduleListWithPagination` instead. Both support their asynchronous counterparts. Output shows the typed route/schedule/member/vehicle fields and pagination metadata when available. An empty list is successful; missing data or unsuccessful responses return exit code 1. Invalid input or missing credentials returns 2. Credentials and response diagnostics are not printed.

## Paths used by this SDK

| Command | Request |
| --- | --- |
| `update` | `PUT /modules/api/v5.0/recurring-routes/schedules/{scheduleUid}` |
| `update-route` | `PUT /modules/api/v5.0/recurring-routes/route-schedules/{routeId}` |
| `delete-items` | `DELETE /modules/api/v5.0/recurring-routes/route-schedules/{routeId}/items` |
| `list` | `GET /modules/api/v5.0/recurring-routes/route-schedules` |
| `list <page> <per-page>` | `GET /modules/api/v5.0/recurring-routes/route-schedules/pagination` |

These are the paths constructed by the existing public manager, with bearer authentication. The delete request uses its existing empty JSON object body. Historical aliases listed in issue #240, such as `/api.v5/schedules`, `/api.v5/route-schedule`, and the shorter `/api/v5.0/route-schedules` paths, are not verified by these examples. Offline tests verify the SDK requests and synthetic responses, not live server availability or alias equivalence.
