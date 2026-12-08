# Operational Assessment report settings

`OperationalAssessmentReportSettingsManager` provides synchronous `GetReportSettings(userId)` and asynchronous `GetReportSettingsAsync(userId, cancellationToken)` reads. Both request `GET https://oa.route4me.com/api/v1/report/settings/?user_id=...`, including the trailing slash, without a request body.

Supply an Operational Assessment API key to the constructor and an explicit, nonblank raw user ID to the method. The user ID is encoded once as a query value. Authentication uses the `x-api-key` header; no key or token is placed in the URL. Dispose the manager when finished. The existing Operational Assessment transport throws for unsuccessful HTTP responses, unusable JSON and a null response. Cancellation is available on the asynchronous method.

The response is a single flat object, despite the reference introduction calling it a list. All documented response members are optional. An empty object is a valid response with unavailable values, not fabricated zeroes or a settings record. Unknown members are ignored. Missing and explicit null members remain null; an empty `settings` object is distinguishable from an absent one.

| JSON member | SDK member | Type and meaning |
| --- | --- | --- |
| `created_at`, `updated_at` | `CreatedAt`, `UpdatedAt` | Nullable `long`; unchanged service timestamp values, without date/time conversion |
| `description` | `Description` | Optional text |
| `report_settings.ID` | `ReportSettings.Id` | Optional nested reference, distinct from `settings_id` |
| `settings_id`, `user_id` | `SettingsId`, `UserId` | Optional identifier strings |
| `settings.cost_per_accident`, `resource_base_pay`, `service_time_per_hour`, `miles_per_gallon`, `drive_time_per_hour`, `member_id`, `stop_cost` | Corresponding PascalCase properties on `Settings` | Nullable `long`, matching the integer schema |
| `settings.accidents_per_million_miles`, `metric_tons_of_co2_per_mile`, `operating_cost_mile`, `gallon_fuel_cost` | Corresponding PascalCase properties on `Settings` | Nullable `decimal`, retaining the documented fractional values |

The compiled `ReportSettingsExample.PrintAvailability(operationalAssessmentApiKey, userId, output)` is a callable, explicitly invoked example. It prints only whether the response supplied a `settings` object; it does not print identifiers, settings values, response bodies or credentials. An empty settings object counts as present, not necessarily complete. Exceptions propagate before output, so an HTTP failure is not presented as availability. It is not added to the existing default example runner.

```csharp
using System;
using Route4MeSDKTest.Examples.OperationalAssessment;

// In an application referencing the example source, pass an existing user's ID.
ReportSettingsExample.PrintAvailability(
    Environment.GetEnvironmentVariable("ROUTE4ME_OA_API_KEY"), userId, Console.Out);
```

Contract sources:

- [Rendered GET reference](https://route4me.github.io/route4me-api-docs/#get-report-settings), which documents OA-host requests and header authentication.
- Pinned schemas: [request](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_get.json), [flat response](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_get_response.json), [nested settings](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings.json). The response schema's description says POST; the request reference and captures establish this read as GET. The rendered OA host is used instead of the schema description's different host.
- Pinned cURL [GET path/query example](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Report%20Settings/Report_settings_get.sh) and [recorded flat response](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Report%20Settings/Report_settings_get_RESPONSE.json). The example's query-key authentication is not copied; the documented header alternative is used.

## Create or update settings

`CreateOrUpdateReportSettings(payload)` and `CreateOrUpdateReportSettingsAsync(payload, cancellationToken)` send `POST https://oa.route4me.com/api/v1/report/settings/` with a UTF-8 `application/json` body. The supplied `JObject` is the **bare request object**, not an object inside a `payload` member. The documented members are `settings` (an object with the numeric fields listed above), `user_id` (string), and `description` (string).

Only a non-null object is required by this SDK method. The published payload schema does not mark its inner members as required. Supply the intended user and settings explicitly; the SDK does not add defaults, remove explicit nulls, change the supplied object, or interpret omitted members as a partial update. The public references do not establish partial-update or null-reset semantics. This is a create-or-update operation, not a read or a validation-only request.

The compiled callable example uses the exact public method. Invoking it performs the POST; it is not connected to the default example runner. In an application referencing the example source, supply your own `userId`, `settings` object and `description`:

```csharp
using System;
using Newtonsoft.Json.Linq;
using Route4MeSDKTest.Examples.OperationalAssessment;

var payload = new JObject
{
    ["user_id"] = userId,
    ["settings"] = settings,
    ["description"] = description
};
var response = ReportSettingsExample.CreateOrUpdate(
    Environment.GetEnvironmentVariable("ROUTE4ME_OA_API_KEY"), payload);
// Async alternative: await ReportSettingsExample.CreateOrUpdateAsync(key, payload, cancellationToken).
// Inspect the response in the calling application; this example does not print its contents.
```

The documented POST response is a flat object containing `created_at`, `updated_at`, `description`, `report_settings.ID`, `settings`, `settings_id` and `user_id`, rather than a `data` envelope. The write methods return a `JObject` instead of the GET DTO so that unknown members and any error information remain available.

## Reset custom settings to defaults

`DeleteReportSettings(userId)` and `DeleteReportSettingsAsync(userId, cancellationToken)` send `DELETE https://oa.route4me.com/api/v1/report/settings/?user_id=...` with no body. The explicit, nonblank raw user ID is encoded once. The documented operation **resets custom report settings to default parameters**; it does not delete the user or a generated report. The documented response object contains `message`.

The separate callable example performs only that reset when invoked:

```csharp
var response = ReportSettingsExample.ResetToDefaults(
    Environment.GetEnvironmentVariable("ROUTE4ME_OA_API_KEY"), userId);
// Async alternative: await ReportSettingsExample.ResetToDefaultsAsync(key, userId, cancellationToken).
```

Both writes reuse the independent OA `x-api-key` header and dispose their request, content and response. They send once, without automatic retries. HTTP failures throw before JSON parsing; null, malformed or non-object JSON responses throw. Empty objects and unknown/error members remain visible, with no invented success flag. Neither the response schema nor the captures establish a logical-success discriminator: a 2xx response or a returned `message` alone is not interpreted as proof that the intended settings changed. No exception, response record, identifier, URI or credential is printed by the write examples. Cancellation does not establish whether a server already applied a write.

Write responses preserve unknown JSON members and ISO-looking strings as strings (`DateParseHandling.None`). Numbers follow the SDK's usual Json.NET token handling; the returned object is not an exact-byte or original-number-text representation. The existing typed GET behavior, including its handling of unknown members, is unchanged.

Write contract sources:

- Rendered [POST reference](https://route4me.github.io/route4me-api-docs/#update-default-report-settings) and [DELETE reset reference](https://route4me.github.io/route4me-api-docs/#delete-custom-report-settings) establish the OA origin, trailing slash and independent header authentication.
- Pinned schemas: [POST descriptor](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_create.json), [bare POST body](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_create_data.json), [flat POST response](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_create_response.json), [DELETE query](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_delete.json), and [DELETE response](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Report_settings_delete_response.json).
- Pinned cURL [POST request](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Report%20Settings/Report_settings_create.sh), [request body](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Report%20Settings/Report_settings_create_data.json), [POST response](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Report%20Settings/Report_settings_create_RESPONSE.json), [DELETE request](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Report%20Settings/Report_settings_delete.sh), and [DELETE response](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Windows/Route4Me%20OA/Report%20Settings/Report_settings_delete_RESPONSE.json) corroborate the request and response shapes. Their historical query-key examples are not copied.

The issue #208 cohort now covers all three listed operations. `OperationalAssessmentReportSettingsTests` retains its 34 GET cases. `OperationalAssessmentReportSettingsWriteTests` adds 28 POST/DELETE cases covering the actual sync/async entry points, body preservation, encoded IDs, unknown/error responses, request/response disposal, deterministic deferred delivery, cancellation and the linked callable examples. These 62 cases are declared in the hosted offline manifest; no live service requests are part of either fixture.
