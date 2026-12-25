# Get, update, or delete an existing optimization profile

Set `ROUTE4ME_API_KEY` through your usual secret-management mechanism. From the repository root, select exactly one operation and supply an existing profile ID:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- optimization-profile get EXISTING_PROFILE_ID
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- optimization-profile update EXISTING_PROFILE_ID profile-update.json
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- optimization-profile delete EXISTING_PROFILE_ID
```

`update` changes the selected profile. `delete` removes that profile. Each command invokes one existing synchronous SDK method; it does not create a profile, choose an ID, or chain operations. Supply the raw existing ID, quoting it for your shell when necessary. The example encodes it once as one path segment before passing it to the SDK. Dots, spaces, Unicode, and reserved characters are retained as ID data; literal percent escapes are not decoded. Blank IDs, flag-like IDs beginning with `--`, and dot-navigation segments (`.` or `..`) are rejected. `optimization-profile --help` requires no key and sends no request. The existing runner remains available for other arguments. These commands do not expose an async mode or change any SDK methods.

| Command | Existing method | Current SDK request |
| --- | --- | --- |
| `get` | `GetOptimizationProfileById` | GET `/modules/api/v5.0/optimization-profiles/{id}` |
| `update` | `UpdateOptimizationProfile` | PUT `/modules/api/v5.0/optimization-profiles/{id}` with `OptimizationProfileCreateRequest` JSON |
| `delete` | `DeleteOptimizationProfile` | DELETE `/modules/api/v5.0/optimization-profiles/{id}` with the SDK's empty JSON object |

The SDK host is `https://wh.route4me.com`. Get and update return the profile inside `data`; delete succeeds only when the SDK returns true from its `status` response field. These paths document the current SDK. Equivalence with the collection DELETE and `/api.v5` update paths listed in #234 has not been established.

## Update input

Supply a JSON object using the wire field names in [`OptimizationProfileCreateRequest`](../../../Route4MeSDKLibrary/DataTypes/V5/OptimizationProfiles/OptimizationProfileCreateRequest.cs). Choose all values intentionally for the existing profile. For example, a caller-selected name and default flag can be represented as:

```json
{"profile_name":"Caller-selected name","is_default":false}
```

`is_default` is mandatory in this example because its nonnullable SDK property would otherwise send `false` even when omitted. This is a typed PUT request, not a raw JSON pass-through or a promise of partial-update semantics. Nullable false/zero values and empty arrays are supported by the existing serializer. JSON nulls that the serializer omits cannot clear a value through this example.

Before sending, the example parses the file into the existing request type and compares the resulting SDK JSON with the supplied object. Unknown fields, duplicate keys, trailing content, and any payload that would silently lose or change values are rejected. No file content, request URL, API key, or raw error diagnostics are printed.

Exit codes: `0` for success, `1` for a failed or unusable response, and `2` for invalid arguments/input or a missing API key. Hosted tests build the runner without executing it and invoke these commands only through an in-memory HTTP handler.
