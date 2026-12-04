# Focused API operation examples

`OtherApiOperationsExamples.cs` is compiled by the example project and demonstrates three existing synchronous SDK methods. Set `ROUTE4ME_API_KEY` in your environment. All identifiers, names, and boolean choices come from the caller; these examples do not create setup records or run cleanup operations.

To invoke one example in this repository, replace the body of `Route4MeSDKTest/Program.cs`'s `Main` with the corresponding snippet below. Its existing `using Route4MeSDK.Examples;` imports the example class. Then run the project from the repository root with your actual arguments. Choose only the operation you intend to perform.

## Batch-delete existing orders

```csharp
var response = OtherApiOperationsExamples.BatchDeleteOrders(args, out var error);
bool acknowledged = error == null && response?.Status == true;
Console.WriteLine(acknowledged ? "The SDK acknowledged the deletion request." : "The request was not acknowledged.");
Environment.ExitCode = acknowledged ? 0 : 1;
```

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- <existing-order-id> [<existing-order-id> ...]
```

This calls `OrderManagerV5.BatchDelete` with the JSON body `{"order_ids":[...]}`. It preserves the synchronous `StatusResponse` return type. The separate `BatchDeleteAsync` method returns `Tuple<AsyncStatusResponse, ResultResponse>`; these types are not interchangeable (see issue #171). The example does not provide an async wrapper or normalize the SDK's responses.

A status may reflect HTTP success rather than a per-order outcome, including the SDK's platform-content handling that can overwrite a JSON `status` field. An acknowledgment does not establish that every selected order was deleted. Verify individual outcomes separately if needed.

## Create a master route from an existing route

```csharp
if (args.Length != 3) throw new ArgumentException("Supply an existing route ID, a master route name, and true or false for server sync.");
var response = OtherApiOperationsExamples.CreateMasterRoute(args[0], args[1], bool.Parse(args[2]), out var error);
bool acknowledged = error == null && response?.Status == true;
Console.WriteLine(acknowledged ? "The SDK acknowledged the master-route request." : "The request was not acknowledged.");
if (acknowledged && response.Data != null) Console.WriteLine($"Returned route ID: {response.Data.RouteId}");
Environment.ExitCode = acknowledged ? 0 : 1;
```

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- <existing-route-id> "Your master route name" true
```

This calls `SchedulesManagerV5.CreateMasterRoute` with `route_id`, `route_name`, and the explicit `sync` choice. The `sync` request field controls server processing; it is distinct from using a C# asynchronous method. A successful queued request may have null `Data`, and an acknowledgment does not prove creation has completed. This focused example does not assign a schedule, vehicle, or member automatically.

## Create an optimization profile

```csharp
if (args.Length != 2) throw new ArgumentException("Supply a profile name and true or false for making it the default.");
var profile = OtherApiOperationsExamples.CreateOptimizationProfile(args[0], bool.Parse(args[1]), out var error);
bool returnedProfile = error == null && !string.IsNullOrWhiteSpace(profile?.OptimizationProfileId);
Console.WriteLine(returnedProfile ? $"Returned profile ID: {profile.OptimizationProfileId}" : "No created profile was returned.");
Environment.ExitCode = returnedProfile ? 0 : 1;
```

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- "Your profile name" false
```

This calls `OptimizationProfileManagerV5.CreateOptimizationProfile` with explicit `profile_name` and `is_default`. Setting the latter to true requests that this profile become the default. Advanced settings are outside this basic example; use the SDK's public `OptimizationProfileCreateRequest` when supplying additional configuration. No profile is deleted automatically. The related examples in PR #334 cover reading, updating, and deleting profiles.

## Verified SDK request paths and limits

All three use bearer authentication and JSON through the existing managers:

| Operation | Method and path |
| --- | --- |
| Batch-delete orders | `POST /modules/api/v5.0/orders-platform/batch-delete` |
| Create master route | `POST /modules/api/v5.0/recurring-routes/master-routes` |
| Create optimization profile | `POST /modules/api/v5.0/optimization-profiles` |

Issue #237 omitted the endpoint paths; these are the paths currently constructed by this SDK. No alternate aliases are assumed. The examples use synchronous calls while the separate asynchronous write-response correction in PR #332 is pending. Errors are returned through `ResultResponse`; the snippets do not print raw diagnostics or credentials. Hosted tests use synthetic transport and do not establish live server availability.

Three other operations in #237 remain without focused examples: batch-create orders, batch-update orders, and batch-update address-book contacts. The current order batch serializer emits `order_id` and `order_uuid` even when unset. The contact batch model emits `address_1`, both cached coordinates, both curbside coordinates, and `address_stop_type` by default. Sparse examples could therefore send fields beyond the caller's intended update. These request-intent questions need explicit full-payload coverage or a separately reviewed compatible change; they are not treated here as confirmed server rejections. No SDK serialization behavior is changed by these examples.
