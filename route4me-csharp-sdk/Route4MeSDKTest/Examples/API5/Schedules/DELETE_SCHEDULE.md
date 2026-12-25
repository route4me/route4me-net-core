# Delete an existing schedule

This example uses the synchronous `SchedulesManagerV5.DeleteSchedule` method. It requires both the response correction in [#361](https://github.com/route4me/route4me-net-core/pull/361) and the cleanup query correction in [#280](https://github.com/route4me/route4me-net-core/pull/280). Until the query correction is present in the SDK build, the command refuses to send a request. It checks the actual serialized cleanup key, so it works normally after that correction is integrated.

Set `ROUTE4ME_API_KEY` in your environment. Choose one command explicitly from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- delete-schedule --delete <raw-schedule-uid> --keep-routes
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- delete-schedule --delete <raw-schedule-uid> --delete-associated-routes
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- delete-schedule --help
```

The first command requests schedule deletion without associated-route cleanup. The second also requests deletion of associated routes. Both are destructive. The example creates no setup records and requires an existing schedule UID, `--delete`, and exactly one cleanup choice. There is no default mutation or asynchronous mode.

Supply the raw UID as one quoted argument if necessary. It is one opaque path segment, not a URL or a pre-encoded identifier; the example encodes it once. Dots and other characters are accepted, while blank IDs, control characters, `.`/`..`, URL-shaped input, and command flags in the ID position are rejected. The SDK method itself keeps its existing path-concatenation behavior.

The actual SDK resource is `DELETE https://wh.route4me.com/modules/api/v5.0/recurring-routes/schedules/{scheduleUid}`, with bearer authentication. [The pinned official schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/recurring-routes.json) names `/schedules/{schedule_uid}`, the Boolean query field `with-routes`, and a `ScheduleList` response. The SDK serializes the explicit cleanup choice as `with-routes=0` or `with-routes=1`; #280 removes the old trailing space from that key.

The schema's server uses `/modules/webapi`, whereas the existing SDK uses `/modules/api`. The pinned [PHP deletion method](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/RecurringRoutes/Schedules.php#L184) and [Node deletion method](https://github.com/route4me/route4me-nodejs-sdk/blob/16eea06670dda25fd48e630a18daf045b59c3d93/src/resources/schedules.js#L111) select the same named schedule resource and list response, but use `with_routes` with an underscore. This example follows the canonical hyphenated field; it does not claim those spellings or URL prefixes are interchangeable. The separate collection DELETE path in #239 remains unverified.

For a successful response, `ScheduleList.Data` contains returned schedule records. The example prints only their count, which is not a count of deleted schedules or routes. It prints no schedule names, identifiers, member data, schedule text, response diagnostics, or credentials. Empty `data` is a usable zero-record response; missing/null `data`, null entries, malformed responses, and HTTP failures produce an unconfirmed outcome. A deletion may already have happened when response decoding or delivery fails: inspect the schedule before deciding whether to retry. The example does not repeat the operation after an error; the SDK's existing transport policy is unchanged.

The synchronous deletion reader preserves a string `schedule` verbatim in `Schedule.ScheduleJson`, including an empty string, while retaining legacy arrays in `ScheduleData`. Missing or JSON-null values leave both null. Other fields, public signatures and outbound serialization are preserved. The text property is ignored when serializing a request and does not provide an update round trip.

`DeleteScheduleAsync` is unchanged. Its canonical-string response support remains deferred, and [#332](https://github.com/route4me/route4me-net-core/pull/332) is a prerequisite for reliable asynchronous HTTP failure handling. This example does not expose it. The route-schedule association/item deletion operations in #336 and #365 and the copy-status read in #364 are separate resources.

Exit codes are 0 for a usable response/help, 1 for an unconfirmed deletion outcome, and 2 for invalid input, missing credentials, or unavailable cleanup-query support. Hosted tests compile the actual command and use in-memory HTTP handlers only. They test the current branch's refusal before the query fix, then separately restore only `DeleteScheduleParameters.cs` from pinned #280 commit `8b09c89864a58979f455130e498718fdba2243c3` and test the exact command against success and failure responses. No runner default examples, live calls, or real deletions execute in CI.
