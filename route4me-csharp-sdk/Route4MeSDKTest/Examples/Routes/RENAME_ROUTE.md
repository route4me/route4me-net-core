# Deliberately rename one route

`Route4MeManager.RenameRoute(routeId, routeName, out errorString)` and `RenameRouteAsync(routeId, routeName)` use the dedicated POST `https://api.route4me.com/actions/route/rename_route.php` operation. The query contains `format=json` and the existing legacy `api_key` authentication; the UTF-8 URL-encoded form contains exactly `route_id` and `route_name`. No bearer/header alternative or route alias is inferred. Do not log request URIs or unreviewed SDK error text.

Both inputs must be non-null/nonempty. They remain opaque form values: no GUID restriction, trimming, pre-encoding or normalization is applied. Intentional spaces and Unicode in the new name are preserved. The SDK methods perform the mutation; they do not create a route, read it back or issue additional updates.

## Opt-in example

Set `ROUTE4ME_API_KEY` securely in the environment. From the repository root, supply the existing route ID, exact new name, and the required mutation flag:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- rename-route YOUR_ROUTE_ID "New route name" --rename
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- rename-route YOUR_ROUTE_ID "New route name" --rename --async
```

This renames the specified route. `rename-route --help` sends no request and needs no credentials. Missing input, an absent `--rename`, unknown options and missing credentials fail before transport. The exact command is dispatched before the existing runner; unrelated arguments keep their previous behavior.

Output includes only the independently returned flags, for example `API rename flags: success=true, status=not returned.` It never prints the supplied ID/name, response records, API error text, key or request URI. Exit zero means at least one known flag was true, no known flag was false, and no nonempty API error was returned (or help was requested). False/conflicting/missing flags or an API error produce exit one; transport/null/unreadable results print only `Rename response unavailable.` Invalid input produces exit two. This reports the API reply, not a separate verification that a rename persisted.

## Two published response forms

The pinned official clients agree on the request but illustrate different response members:

- Java [`RoutingManager.renameRoute`](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/main/java/com/route4me/sdk/services/routing/RoutingManager.java), [`RouteRenamedStatus`](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/main/java/com/route4me/sdk/services/routing/RouteRenamedStatus.java), and its [request test](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/test/java/com/route4me/sdk/services/routing/RoutingManagerTest.java) define optional `success` and `error`, with a `{"success":true}` fixture. Its [example](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/examples/java/com/route4me/sdk/examples/routes/RenameRoute.java) requires an explicit route.
- Python [`Route.rename_route`](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/route.py) sends the same form/query, while its [request test](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/tests/test_route.py) returns `{"status":true}` and verifies the legacy query authentication.

The additive .NET `RouteRenameResponse` therefore retains nullable `Success` and `Status` independently, plus the optional `Error` string. Missing/null flags remain null; explicit false remains false. Neither member overrides or aliases the other, including conflicting replies. Unknown fields follow normal DTO behavior and are not represented. No overall success value is invented by the SDK.

Existing typed transport conventions remain unchanged: HTTP/read failures return a null response and SDK error text; an HTTP-success JSON null can return a null response with an empty error. A parsed response's API `Error` stays on that object rather than being rewritten as a transport failure. Request form content is disposed after completion; final response ownership is supplied by dependency #378 (on #271).

This addresses only the dedicated rename row in #181. It is distinct from updating a whole route and from the pending #366 route-update correction. Hosted tests use only synthetic in-memory transport; no example is executed against a service. The exact example is compiled into both the runner and fixture. Retarget and retest against master after #378 and its dependency merge, then complete ordinary review; do not merge into the dependency branch.
