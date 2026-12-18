# Operational Assessment statistics

`OperationalAssessmentStatisticsManager` uses an Operational Assessment API key in the `x-api-key` header on `https://oa.route4me.com`. Each operation is a bodyless GET under `/api/v1/statistics/`. The key is not added to the query string. Dispose the manager when finished.

| Synchronous method (also available with an `Async` suffix) | Resource under `/api/v1/statistics/` | Additional optional arguments |
| --- | --- | --- |
| `GetGpsTrackStatistics` | `gps-track/received/count-grouped` | None |
| `GetAnalysisSessionStatistics` | `analysis-session/created/count-grouped` | None |
| `GetDepotDetectionStatistics` | `depot/detected/count-grouped` | `groupField`, `distinct` |
| `GetRouteCreationStatistics` | `route/created/count-grouped` | `algorithmType` |
| `GetRouteDestinationStatistics` | `route-destination/created/count-grouped` | None |
| `GetStopDetectionStatistics` | `stop/detected/count-grouped` | None |
| `GetTelematicsConnectionStatistics` | `telematic-connection/created/count-grouped` | None |

Construct `OperationalAssessmentStatisticsQuery(fromTimestamp, trimTimestamp)` with the required start/end Unix timestamps (`from_ts`, `trim_ts`). Both use 64-bit integers and invariant formatting; zero is sent explicitly. Optional properties are `GroupPeriod` (`group_period`), `FilterName` (`filter_name`) and `FilterValue` (`filter_value`). For example, use `FilterName = "member_id"` and supply that member's ID as `FilterValue`. Values are query-encoded once. Null omits an option; an explicit empty string is sent unchanged. The query object is not modified by the manager.

Depot-only `groupField` maps to `group_field` (documented values: empty, `member_id`, `device_id`), and `distinct` maps to the documented string flag (`1`, `yes`, `true`, `0`, `no`, `false`). Route-only `algorithmType` maps to `algorithm_type` and is an opaque string. These options are not forwarded to other operations. The SDK does not infer period defaults: the published reference and request schemas disagree for some resources. Supply a period such as `1h` when a particular grouping is required; otherwise the service chooses its default.

Each method returns `OperationalAssessmentCount[]` from the response's `data` array. An empty array stays empty. `Counter` is nullable `long`, so an absent count is distinct from zero; `Time` retains the service's string label. `AdditionalFields` exposes any other row members as parsed JSON tokens, including field-grouping keys. Do not assume that the number of returned buckets is the number of events or sum buckets with overlapping grouping. A created analysis session also does not establish that a route was detected.

HTTP errors throw `HttpRequestException`; unavailable/malformed response envelopes and invalid counts throw a Newtonsoft JSON exception. A missing/null `data` array is an error rather than an empty result. A null query is rejected before sending. Async methods accept an optional `CancellationToken`; synchronous methods unwrap the same operation. No existing SDK methods or serializers are changed.

## Call the compiled example

The example is an explicit callable method in the existing example project. It is not added to the default runner and creates or changes no resources. Calling it makes seven statistics reads with the supplied query and prints only the seven bucket counts. It propagates failures to the caller; earlier successful lines may already have been written if a later operation fails. Do not log raw errors or response data if they may contain account information.

```csharp
using System;
using Route4MeSDKLibrary.QueryTypes;
using Route4MeSDKTest.Examples.OperationalAssessment;

var query = new OperationalAssessmentStatisticsQuery(fromTimestamp, trimTimestamp)
{
    GroupPeriod = "1h"
};
StatisticsExample.PrintBucketCounts(
    Environment.GetEnvironmentVariable("ROUTE4ME_OA_API_KEY"), query, Console.Out);
```

`fromTimestamp` and `trimTimestamp` above are explicit values chosen by the caller. No credentials are embedded in source. The offline cohort compiles this exact example source and uses a synthetic in-memory transport; it makes no live requests.

## Contract references

The [published statistics reference](https://route4me.github.io/route4me-api-docs/#statistics) supplies the OA origin, header authentication, endpoint tables, options and response examples. The [pinned depot request schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Statistics_depot_detected.json) and [response schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/Statistics_depot_detected_response.json) establish required time bounds and `data` entries with integer `counter` and string `time`. The [pinned statistics examples and captures](https://github.com/route4me/route4me-curl/tree/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Statistics) cover all seven reads. For route destinations, the section endpoint, examples and schema consistently use `route-destination/created`; the rendered HTTP shorthand under that section contains a different path and is not used here.
