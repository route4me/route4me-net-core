# Read one existing address-book job result

The `address-book-job-result` example calls the existing `AddressBookContactsManagerV5.GetContactsJobResult` or `GetContactsJobResultAsync`. It performs one read-only GET, without creating a job, starting an export, polling, or downloading a file.

Set `ROUTE4ME_API_KEY` securely in the environment. From the repository root, supply the raw ID of an existing job:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- address-book-job-result YOUR_JOB_ID
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- address-book-job-result YOUR_JOB_ID --async
```

`address-book-job-result --help` needs no credentials and sends no request. The exact command is dispatched before the existing example runner; unrelated arguments keep their previous behavior. Empty IDs, the reserved `--help`/`--async` tokens in the ID slot, and dot-only path segments are rejected before transport. Other raw IDs remain opaque and are encoded once as a path segment before passing to the existing SDK. Do not pre-encode the ID.

The output is only `SDK job result status flag: true` or `SDK job result status flag: false`. It describes the `StatusResponse.Status` value returned by the SDK. That property is a non-nullable boolean: a missing `status` member is indistinguishable from explicit false. Unknown response fields are not represented by this DTO. Neither printed value is a claim that deliveries occurred, every requested change succeeded, an export file exists, or a job completed. A null response, unreadable JSON or HTTP/transport error prints only `Address-book job result unavailable.` The example never prints the ID, key, raw response or diagnostics.

Exit code zero means a flag was displayed (including false) or help was requested. One means the result was unavailable; two means missing credentials or invalid command input. Existing SDK behavior and public response types are unchanged.

## Exact path and reference limits

The actual SDK request is GET `https://wh.route4me.com/modules/api/v5.0/address-book/job-tracker/result/{jobId}`, with bearer authentication, no request body, and no operation-specific query parameters. The current official [Python resource](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/address_book_v5.py), [endpoint constants](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/api_endpoints.py) and [V5 transport](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/api.py) independently use that path and authentication.

The older [PHP constant](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/Enum/Endpoint.php), [cURL example](https://github.com/route4me/route4me-curl/blob/643121fcc1fec191296281da8d972f9c5e432346/API_5/Windows/AddressBook/get_address_job_result.bat), and [schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/address-book.json) spell the resource with an additional `/addresses` segment. The schema's `JobResult200` illustrates `{ "status": true }`, and the PHP method returns a boolean, but no equivalence between those paths is asserted here. The ticket's `/job/{jobId}/result` spelling is also unconfirmed. This example demonstrates the named .NET SDK methods, not an alias or live service availability.

## Remaining #229 coverage

This inventory was checked against master `8e08f8e` and the pending PR heads. Pending examples are not represented as merged.

| Ticket rows | Coverage |
| --- | --- |
| 1: locations list | #328 provides the example. |
| 2: delete by area | No exact example on master; separate async result fix #285 and shared transport dependencies remain relevant. |
| 3, 7, 9: paginated GET, clustered GET, custom fields | #350 supplies the read-only examples. |
| 4: paginated POST | Still blocked for a usable general example: the current overload sends empty text/plain; its Filter array also differs from the schema's object. No change here. |
| 5, 6: export by area IDs/areas | Exact examples remain absent; the existing export example uses address IDs instead. These operations queue work and are not this result lookup. |
| 8: clustered POST | #377 provides the example and additive flat cluster fields. |
| 10: job result | This example calls the result endpoint once; existing GetContactJobStatus examples call the different status endpoint. |
| 11: multiple addresses by IDs | Existing SearchLocationsByIDsAsync.cs exercises the method but creates/deletes test contacts and prints them. It is not a read-only lookup of caller-supplied IDs. |
| 12: save geocoded addresses | #307 fixes JSON serialization; a runnable example remains absent. |
| 13, 14: update by areas | Two historical spellings of one SDK operation; no exact example on checked master. |

#380 (group collection), #382 (group-rule contact filtering), and #383 (bulk-update response/example) cover separate operations, not additional rows of #229. This grouped ticket remains partial.

The exact example source is compiled into the real runner and the hosted offline fixture. Synthetic responses cover both sync/async paths, request construction, flag/missing/null behavior, HTTP errors, opaque ID encoding, invalid input and output. No live credentials or service calls are used. This branch depends on #359 for final GET response ownership; it must be retargeted/retested on master after that dependency merges, then complete ordinary review.
