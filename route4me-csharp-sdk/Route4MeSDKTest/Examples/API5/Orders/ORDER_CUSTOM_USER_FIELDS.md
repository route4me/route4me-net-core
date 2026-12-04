# Read top-level V5 custom order fields

`OrderManagerV5.GetOrderCustomUserFields` and `GetOrderCustomUserFieldsAsync` read `GET https://wh.route4me.com/modules/api/v5.0/order-custom-user-fields`. They use bearer authentication, no request body and no operation-specific query parameters.

The compiled `OrderCustomUserFieldsExample` obtains the key from the process environment variable `ROUTE4ME_API_KEY`. It does not print field names, labels, values, credentials or error details. Invoke it from your entry point; the default repository example runner is unchanged.

```csharp
var response = Route4MeSDK.Examples.OrderCustomUserFieldsExample.Read(out var error);
if (error != null || response?.Data == null)
    System.Console.WriteLine("Custom order fields unavailable.");
else
    System.Console.WriteLine($"Custom order fields returned: {response.Data.Length}");
```

Or, from an async entry point:

```csharp
var result = await Route4MeSDK.Examples.OrderCustomUserFieldsExample.ReadAsync();
if (result.Item2 != null || result.Item1?.Data == null)
    System.Console.WriteLine("Custom order fields unavailable.");
else
    System.Console.WriteLine($"Custom order fields returned: {result.Item1.Data.Length}");
```

For an application that already obtains its credentials securely, call the manager directly:

```csharp
var manager = new Route4MeSDKLibrary.Managers.OrderManagerV5(apiKey);
var response = manager.GetOrderCustomUserFields(out var error);
// Or: var result = await manager.GetOrderCustomUserFieldsAsync();
```

`OrderCustomUserFieldsResponse.Data` preserves the response array, including the difference between missing/null data and an empty array. Each `OrderCustomUserField` exposes nullable numeric field/owner identifiers, field name, label, type, and string-array type information. Optional numeric identifiers remain null when absent and preserve explicit zero. Treat null response or data as unavailable rather than a successful empty result.

The production host, independently supported bearer authentication and response envelope come from the [pinned public OpenAPI contract](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/order-custom-user-fields.json). This GET follows `ResponseAll.data` and `ResponseOne`, whose `order_custom_field_type_info` is an array of strings. The schema's create-input object shape is a different contract. The new operation uses the SDK's existing DataContract GET reader and `ResultResponse` error convention.

The existing methods address separate resources and retain their signatures, models and endpoints:

| Existing operation | Request resource | Response |
| --- | --- | --- |
| `Route4MeManager.GetOrderCustomUserFields[Async]` | `/api.v4/order_custom_user_fields.php` on the legacy host | Bare array of legacy `OrderCustomField`; type information is `CustomOrderTypeInfo`. |
| `OrderManagerV5.GetCustomUserFields[Async]` | `/modules/api/v5.0/orders-platform/order-custom-user-fields` | `CustomUserFieldsResponse.data` with UUID-based fields and object-shaped type information. |
| New `OrderManagerV5.GetOrderCustomUserFields[Async]` | `/modules/api/v5.0/order-custom-user-fields` | `OrderCustomUserFieldsResponse.data` with numeric field and owner IDs and string-array type information. |

This adds only the top-level GET row of [#204](https://github.com/route4me/route4me-net-core/issues/204). Existing orders-platform custom-field GET/DELETE and order-history methods are separately documented in that issue; order grouping remains unresolved. The old `/orders/custom-fields` ticket label is not used as an endpoint alias, and no existing caller is redirected.

Hosted offline tests invoke both public manager methods and this exact compiled example with synthetic responses. They verify the root path, bearer header, absence of query credentials/body, typed values, missing/empty data, HTTP/JSON failures and the unchanged orders-platform GET contract. They do not establish live service availability.
