# Read Operational Assessment report settings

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

This implements the GET row of issue #208. Creating settings with POST and deleting/resetting settings with DELETE remain outside this change.

`OperationalAssessmentReportSettingsTests` exercises the public sync/async methods and the linked example against an in-memory handler. The hosted offline manifest expects 34 cases; no live service requests are part of this cohort.
