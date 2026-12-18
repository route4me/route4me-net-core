# List recurring-route schedules

Set `ROUTE4ME_API_KEY` through your usual secret-management mechanism. From the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedules list
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- schedules list --async
```

The commands use `SchedulesManagerV5.GetSchedulesList` and `GetSchedulesListAsync`, respectively. Both make one GET request to `https://wh.route4me.com/modules/api/v5.0/recurring-routes/schedules`, without pagination parameters. They print the returned schedule count, UIDs, and names. An empty `data` array is successful. Missing or unusable data and HTTP errors return a generic message without printing request URLs, API keys, or raw diagnostics.

This lists schedule definitions. The separate `/recurring-routes/route-schedules` resource lists associations between routes and schedules; it is not substituted for this operation. No automatic pagination, creation, update, deletion, or copy-status check runs. The existing example runner remains available for other arguments. `schedules --help` requires no key and sends no request.

Exit codes: `0` for success, `1` for a failed or unusable response, and `2` for invalid arguments or a missing API key.

## Remaining operations from #239

- **Delete schedule:** the SDK method targets DELETE `/modules/api/v5.0/recurring-routes/schedules/{scheduleUid}` and accepts `DeleteScheduleParameters.WithRoutes` to control deletion of associated routes. Its query name currently contains a trailing space (`with-routes `); #280 corrects it. Deletion is deferred until that fix is available, so this example offers no mutation command or synthetic workaround. The issue's additional collection DELETE `/api/v5.0/schedules` is not established as equivalent.
- **Check copied-route status:** the existing `IsRouteScheduleCopied` methods target GET `/modules/api/v5.0/recurring-routes/scheduled-routes/is-copy/{routeId}` and explicitly mark their response structure unfinished. That differs from the issue's `/recurring-routes/schedules/is-copied` path. The response meaning and path distinction remain open under #207; the example does not infer copy status from a generic success flag.

#310 concerns schedule updates and caller-input preservation; this list example does not update schedules. Hosted validation builds the runner without executing it, then invokes the list commands with an in-memory HTTP handler. No live service calls are used.
