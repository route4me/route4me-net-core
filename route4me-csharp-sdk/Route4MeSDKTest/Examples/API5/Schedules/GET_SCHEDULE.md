# Read an existing schedule

Run only the explicit `get-schedule` command. It calls `SchedulesManagerV5.GetSchedule` (or `GetScheduleAsync` with `--async`) and does not create, update, replace, or delete anything.

Set `ROUTE4ME_API_KEY` in your environment, then run from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- get-schedule <raw-schedule-uid>
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- get-schedule <raw-schedule-uid> --async
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- get-schedule --help
```

Supply an existing UID as one quoted argument when necessary. It is an opaque raw identifier, not a URL or an already-encoded value: the example escapes it once as one path segment. Dots and other characters are preserved through that encoding; empty values, control characters, `.`/`..`, and command flags in the UID position are rejected. The SDK method itself retains its existing path-concatenation behavior. The existing example runner remains available for other commands.

The request uses the SDK's existing `GET https://wh.route4me.com/modules/api/v5.0/recurring-routes/schedules/{scheduleUid}` path with bearer authentication. This agrees with the [pinned PHP endpoint](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/Enum/Endpoint.php) and [getSchedule client](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/RecurringRoutes/Schedules.php). The [official recurring-routes schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/recurring-routes.json) documents `/modules/webapi/v5.0/recurring-routes` as its server. This example does not claim those prefixes are interchangeable, and does not use the historical `/api.v4/route.php` label in issue #241.

The response is a `ScheduleList` containing `Data`. The schema and [pinned PHP Schedule model](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/RecurringRoutes/Schedule.php) define each `schedule` value as a string containing schedule JSON. For these two GET methods, `Schedule.ScheduleJson` preserves that exact string, including an empty string; it does not parse or validate an inner document. The existing `ScheduleData` property still holds legacy JSON arrays. For a missing or JSON-null `schedule`, both properties are null. An array is never wrapped around a string or inferred from an object.

`ScheduleJson` is read-only to callers and ignored by both serializers. It is a response observation, not an update payload: passing the returned object to an update method does not round-trip its text. Existing outbound contracts are unchanged. GetSchedulesList/GetSchedulesListAsync and synchronous DeleteSchedule use the same response reader; other schedule methods keep their existing readers. Schedule requests continue to use Newtonsoft serialization; the DataContract serializer still rejects the existing `JToken` contract. This GET example does not establish the other methods' text-reading or writing behavior.

Only the number of schedules, the number with text, and the number with legacy arrays are printed. An empty `data` array is a successful zero result; absent/null `data` or null entries are reported as unavailable. Names, UIDs, schedule contents, response errors and credentials are not printed. Exit codes are 0 for success/help, 1 for request/response failure and 2 for invalid input or missing credentials.

Hosted regression tests compile the exact example and use an in-memory HTTP handler. They compare the scoped reader with the original reader for arrays, metadata, absent values and errors; they do not establish live endpoint availability. Other #241 operations remain separate.
