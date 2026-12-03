# Activity feed example

From the repository root, view the arguments without making a request:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- activity-feed --help
```

Provide your API key through the `ROUTE4ME_API_KEY` environment variable using your normal secret-management setup. Then request one page:

```powershell
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- activity-feed 10 0
```

`limit` is a positive integer (default `10`); `offset` is a nonnegative integer (default `0`). The command calls `Route4MeManager.GetActivityFeed`, which reads `GET /api.v4/activity_feed.php`, and prints the returned activity IDs and messages. The existing `GetActivities` examples use a different endpoint, `/api/get_activities.php`.

This explicit command runs only the activity-feed example. An unknown command, invalid arguments, or a missing API key exits before any request. Exit codes are `0` for success or help, `1` for a failed request, and `2` for invalid configuration. The example runner's existing no-argument behavior is unchanged; always include the command shown above.

Hosted checks build the example and invoke it only with an in-memory HTTP handler and dummy credentials.
