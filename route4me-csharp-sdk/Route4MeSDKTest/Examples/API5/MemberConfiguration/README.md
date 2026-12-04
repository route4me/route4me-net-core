# Read member configuration settings

`MemberConfigurationManagerV5` adds a read-only GET for the documented resource:

```text
https://wh.route4me.com/modules/webapi/v5.0/member-configuration-settings/
```

The trailing slash combines the server URL with the `/` operation in the [pinned public OpenAPI contract](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/member-configuration-settings.json). That contract independently permits bearer authentication. The SDK uses its existing V5 bearer transport, with no request body or query credential.

Set `ROUTE4ME_API_KEY` in your process environment, then call this compiled example from your entry point. The default repository example runner is unchanged. This unfiltered read prints only the number of returned settings:

```csharp
var response = Route4MeSDK.Examples.MemberConfigurationSettingsExample.Read(
    mcs: null, configKey: null, out var error);
if (error != null || response?.Result != "OK" || response.Data == null)
    System.Console.WriteLine("Member configuration unavailable.");
else
    System.Console.WriteLine($"Settings returned: {response.Data.Length}");
```

For an async entry point:

```csharp
var result = await Route4MeSDK.Examples.MemberConfigurationSettingsExample.ReadAsync();
if (result.Item2 != null || result.Item1?.Result != "OK" || result.Item1.Data == null)
    System.Console.WriteLine("Member configuration unavailable.");
else
    System.Console.WriteLine($"Settings returned: {result.Item1.Data.Length}");
```

Both optional query fields, `mcs` and `config_key`, accept caller-supplied strings. Null omits a field; an explicit empty string is sent unchanged. The example accepts them as `mcs` and `configKey`. For direct SDK use, pass a `MemberConfigurationSettingsParameters` object to `GetMemberConfigurationSettings` or `GetMemberConfigurationSettingsAsync`; a null parameter object requests the unfiltered resource. The existing query serializer performs the URL escaping without altering the supplied object. No selector values or configuration keys are guessed by the example.

The returned `MemberConfigurationSettingsResponse` preserves `result` and `data`. Its items expose the five documented fields: `MemberId`, `ConfigKey`, `ConfigValue`, `IsHiddenValue`, and `CanUnhideValue`. Optional identifiers and flags remain null when not returned, preserving zero and false when present. Missing/null data is distinct from an empty array, and an absent result string is not replaced with `OK`. The methods retain the existing SDK error convention: synchronous `out ResultResponse`, or the asynchronous tuple's `Item2`. The service's result string remains available for the caller to inspect separately.

Configuration data can be sensitive. These examples never print keys, values, raw responses, filters, or error details. Visibility flags are returned as metadata; no unhide or write operation is performed. Use your application's access controls before consuming or displaying returned values.

The existing V4 `Route4MeManager.GetConfigurationData[Async]` and configuration write methods remain unchanged at `/api.v4/configuration-settings.php` on the legacy host. Their existing models are unchanged as well.

[#202](https://github.com/route4me/route4me-net-core/issues/202) names `/modules/api/v5.0/member-configuration-settings`. Its pinned cURL capture has the same response keys, but it does not establish bearer authentication for that alternate path. This implementation uses only the documented `/modules/webapi/v5.0/.../` path. Equivalence and bearer support for the shorter `/modules/api/v5.0/...` alias remain unconfirmed; no redirect or fallback is attempted. This read does not add the schema's create, update or delete operations.

Hosted offline tests call both public manager methods and this exact compiled example through an in-memory message handler. They verify the exact host/path, query options and escaping, bearer header, lack of a body/query credential, all five response fields, missing/zero/false values, null/empty data and HTTP/JSON errors. Only synthetic fixture strings are used. The tests do not establish live service availability or alias behavior.
