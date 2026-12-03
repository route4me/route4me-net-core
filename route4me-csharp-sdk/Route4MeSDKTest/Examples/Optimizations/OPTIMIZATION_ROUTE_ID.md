# Read a route ID from an existing optimization

Set `ROUTE4ME_API_KEY` in the process environment using your normal secret-management mechanism. Supply an optimization ID that already belongs to your account. From the repository root, run:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- route-id "existing-optimization-id"
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- route-id "existing-optimization-id" --async
```

The explicit `route-id` command calls `Route4MeManager.GetRouteId`, or `GetRouteIdAsync` when `--async` is supplied. Both methods send a GET to `https://api.route4me.com/api.v4/optimization_problem.php` with `optimization_problem_id` and `wait_for_final_state=1`. The SDK supplies the API key. The command does not create, modify, or remove an optimization or route.

On success, the command prints the first route's ID only. An optimization can contain multiple routes; this helper returns only the first. An empty or missing routes collection produces no route ID. The SDK's request asks the service to wait for the optimization's final state, subject to the configured request timeout.

Exit codes are 0 for a returned route ID, 1 for a failed request or no route ID, and 2 for invalid arguments or missing credentials. `route-id --help` prints usage without credentials or a request. Failures print generic messages rather than raw request/response diagnostics.

Other example commands retain their existing behavior. The focused hosted regression fixture links this example source and invokes it with synthetic HTTP responses; it does not create optimizations, contact the service, or use live credentials.
