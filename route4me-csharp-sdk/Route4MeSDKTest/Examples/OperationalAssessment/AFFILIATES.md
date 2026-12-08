# Read Operational Assessment affiliates

These three operations require an administrator's Operational Assessment access. Construct `OperationalAssessmentAffiliateManager` with an OA API key; authentication uses only the `x-api-key` header. Dispose the manager when finished. No application key or token is added to the URL.

| Methods (sync / async) | GET resource under `https://oa.route4me.com/api/v1/` | Response |
| --- | --- | --- |
| `GetAffiliates` / `GetAffiliatesAsync` | `user/affiliates` | `OperationalAssessmentAffiliateList`, with `Data` array |
| `GetActiveAffiliates` / `GetActiveAffiliatesAsync` | `user/affiliates/active` | `OperationalAssessmentAffiliateList`, with `Data` array |
| `GetAffiliate` / `GetAffiliateAsync` | `user/affiliates/{affiliate_id}` | `OperationalAssessmentAffiliateResponse`, with one `Data` object |

The list includes deleted affiliates; the active list excludes them. The detail ID is supplied as raw text and encoded once as a path segment. Blank IDs and the navigation segments `.` and `..` are rejected before sending. All three requests have no body. Async methods accept an optional cancellation token. HTTP errors and unusable response JSON throw through the existing OA transport.

Only the all-affiliates method accepts an optional `int? limit`, based on the pinned Linux example's `limit=500`. Null omits it. The published parameter tables and schemas do not establish its default, valid range, page/offset/cursor parameters or total-count metadata. No automatic paging or pagination completeness is claimed. The printed count is the number of rows returned, not an account-wide total.

The shared affiliate model follows the referenced `User_admin` schema: optional string properties `UserId`, `CompanyName`, `PhoneNumber`, `Locale`, `FirstName`, `LastName`, `Timezone`, `Website` and `Email`, plus nullable integer `Measurement`. No measurement enum or unit meaning is inferred. Missing and null values remain null, including `Data`; an empty list remains an empty array. Unknown JSON members are ignored. The recorded responses include null locale/timezone fields, which are retained as null rather than replaced with defaults.

## Callable example

The compiled `AffiliateReadExample.PrintCounts` explicitly reads the supplied affiliate, the all-affiliates list and the active list. It prints only returned counts and detail availability after all requests succeed. It does not print names, contact information, IDs, raw bodies or credentials, and it is not added to the default runner. A failed request propagates before output.

```csharp
using System;
using Route4MeSDKTest.Examples.OperationalAssessment;

// In an application referencing the example source, provide an existing raw affiliate ID.
AffiliateReadExample.PrintCounts(
    Environment.GetEnvironmentVariable("ROUTE4ME_OA_API_KEY"), affiliateId, Console.Out, limit: 500);
```

## Contract evidence and remaining scope

- Rendered provider documentation: [all affiliates](https://route4me.github.io/route4me-api-docs/#affiliate-list), [active affiliates](https://route4me.github.io/route4me-api-docs/#active-affiliate-list), [affiliate detail](https://route4me.github.io/route4me-api-docs/#get-an-affiliate). These sections bind the OA host and `x-api-key` header to the operations. The generic schema descriptions use a different host; this implementation uses the rendered and captured OA requests without asserting an alias.
- Pinned requests: [all](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_all_affiliates.json), [active](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_active_affiliates.json), [detail](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_affiliate_info.json). Detail requires `affiliate_id`; the list schemas add no non-authentication parameters.
- Pinned responses: [all](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_all_affiliates_response.json), [active](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_active_affiliates_response.json), [detail](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_affiliate_info_response.json), [affiliate fields](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/oa/User_admin.json).
- The pinned [Linux list request](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Affiliates/User_all_affiliates.sh) supplies `limit=500`. Its sibling `User_all_affiliates_RESPONSE.json`, `User_active_affiliates_RESPONSE.json` and `User_affiliate_info_RESPONSE.json` confirm the two array envelopes and one object envelope, respectively. Their query-key authentication is not copied; the documented header alternative is used.

This covers only issue #221's **List affiliates**, **List active affiliates** and **Get affiliate** rows. The remaining 27 checklist rows are unchanged, including affiliate writes. Further pagination requires a documented page/offset/cursor request and response contract; no such fields were established by these references.

The hosted offline manifest declares 43 `OperationalAssessmentAffiliateTests` cases. They exercise the real sync/async manager methods and the linked callable example through an in-memory handler, without live provider calls.
