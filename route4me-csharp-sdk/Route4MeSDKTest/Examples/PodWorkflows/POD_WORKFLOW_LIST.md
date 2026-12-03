# List POD workflows

Set `ROUTE4ME_API_KEY` in the process environment using your normal secret-management mechanism. From the repository root, run:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- pod-workflows
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- pod-workflows 10
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- pod-workflows 10 "returned-cursor" --async
```

The explicit `pod-workflows` command lists one page using `PodWorkflowManagerV5.GetPodWorkflows`, or `GetPodWorkflowsAsync` when `--async` is last. It reads existing workflows and does not create, update, or delete any. The SDK selects its configured workflows endpoint and supplies V5 bearer authentication.

The optional page size must be a positive integer; it defaults to 25. To retrieve another page, supply the next cursor printed by the previous invocation after the page size. Treat the cursor as an opaque value and quote it when needed by your shell. This example does not automatically fetch every page.

Output includes each workflow GUID and title, the returned count and total, and the next page cursor when present. Empty pages are successful. Exit codes are 0 for success, 1 for request failure, and 2 for invalid arguments or a missing API key. `pod-workflows --help` prints usage without credentials or a request. Request failures print a generic message without dumping response diagnostics.

Existing example commands retain their behavior. The focused hosted regression fixture links this example source and invokes the command with an in-memory HTTP handler; its checks use no live credentials or API calls.
