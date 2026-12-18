# Read-only address book examples

`AddressBookReadExamples.cs` is compiled with the example project. It calls the existing `AddressBookContactsManagerV5` GET methods synchronously or asynchronously. It does not create contacts, change the default runner, or print response data. Set `ROUTE4ME_API_KEY` in your process environment before invoking a method; no key belongs in source or command arguments.

Call these methods from your own entry point, or deliberately replace the existing example runner's `Main` body with one of these snippets. Running the repository's unmodified example runner is not how to select this guide.

```csharp
var page = Route4MeSDK.Examples.AddressBookReadExamples.ReadPage(
    page: 1, perPage: 10, display: "all", query: null, out var error);
if (error != null || page?.Results == null)
    System.Console.WriteLine("Address page unavailable.");
else
    System.Console.WriteLine($"Records in this page: {page.Results.Length}");
```

```csharp
var clusters = Route4MeSDK.Examples.AddressBookReadExamples.ReadClusters(
    display: "unrouted", query: null, out var error);
if (error != null || clusters?.Clusters == null)
    System.Console.WriteLine("Address clusters unavailable.");
else
    System.Console.WriteLine($"Cluster entries: {clusters.Clusters.Length}");
```

```csharp
var fields = Route4MeSDK.Examples.AddressBookReadExamples.ReadCustomFields(out var error);
if (error != null || fields?.CustomFields == null)
    System.Console.WriteLine("Custom fields unavailable.");
else
    System.Console.WriteLine($"Custom fields: {fields.CustomFields.Length}");
```

In an async entry point, use `await ReadPageAsync(1, 10, "all", null)`, `await ReadClustersAsync("unrouted", null)`, or `await ReadCustomFieldsAsync()` on the same class. Their tuples contain the typed response in `Item1` and the SDK error in `Item2`; check both and the expected collection just as in the synchronous examples. A missing collection is unavailable; an empty array has a count of zero. These examples pass search text unchanged and accept the exact display values `all`, `routed`, and `unrouted`. Page and page size must be positive. They retrieve one page, not the entire address book. The server's `Total` is distinct from the number of returned entries.

The returned objects may contain contact information, coordinates, or custom-field values. The snippets intentionally print counts only and do not log raw responses, search strings, or SDK error messages.

## Actual requests and ticket coverage

For the V5 rows below, paths are relative to `https://wh.route4me.com/modules/api/v5.0/address-book`. The SDK puts authentication in the bearer header. The three new reads have no request body. Page reads send `page`, `per_page`, `display`, and optional `query`; cluster reads send `display` and optional `query`; custom fields have no operation-specific query parameters. The methods use the SDK's existing DataContract response reader.

This inventory follows all 14 rows of [#229](https://github.com/route4me/route4me-net-core/issues/229), checked against public master `8e08f8e`. The issue's shorter `/api/v5.0/...`, `/api.v5/...`, and V4 paths are not asserted to be aliases for these SDK requests.

| Row | Requested operation | Actual SDK request | Example coverage |
| --- | --- | --- | --- |
| 1 | List locations | GET `/locations/list` | The separate [#328](https://github.com/route4me/route4me-net-core/pull/328) provides the example for `LocationManagerV5.GetLocationsList`; not duplicated here. Its V4 alias remains unverified. |
| 2 | Delete contacts by area | DELETE `/addresses/delete-by-areas` | No exact example on checked master. `RemoveSearchedContacts.cs` deletes explicit IDs, not areas. Mutating operation outside this guide. |
| 3 | Get contacts paginated, GET | GET `/addresses/index/pagination` | `ReadPage` and `ReadPageAsync` here. The older `GetAddressBookContactsAsync.cs` calls `/addresses/index/all`, not this paginated method. |
| 4 | Get contacts paginated, POST | POST `/addresses/index/pagination` | Remains open: the current SDK body overloads explicitly supply empty `text/plain` content, so this guide does not present them as working body-filter examples. |
| 5 | Export addresses by area IDs | POST `/addresses/export-by-area-ids` | No exact example on checked master. The existing `ExportAddresses/ExportAddressesAsync.cs` exports selected address IDs through `/addresses/export`. Export-to-store work is outside this guide. |
| 6 | Export addresses by areas | POST `/addresses/export-by-areas` | No exact example on checked master; distinct from the existing address-ID export. |
| 7 | Get contacts clustered, GET | GET `/addresses/index/clustering` | `ReadClusters` and `ReadClustersAsync` here. |
| 8 | Get contacts clustered, POST | POST `/addresses/index/clustering` | Existing SDK body overload; no exact example on checked master. This guide exercises the GET overload only. |
| 9 | Get address custom fields | GET `/addresses/custom-fields` | `ReadCustomFields` and `ReadCustomFieldsAsync` here. |
| 10 | Get asynchronous job result | GET `/job-tracker/result/{jobId}` | Remains open. `GetContactJobStatus.cs` and its async counterpart call `/job-tracker/status/{jobId}` instead. The SDK result method returns `StatusResponse`, not an exported contact collection. |
| 11 | Get multiple addresses by IDs | POST `/addresses/show` | Existing [SearchLocationsByIDsAsync.cs](SearchLocationsByIDsAsync.cs) calls `GetAddressBookContactByIdsAsync`. It is obsolete, creates/deletes test contacts, and prints contacts; it is not a read-only example to run against an existing address book. `GetDepotsFromAddressBookAsync.cs` also calls this by-ID method despite its name. |
| 12 | Save geocoded addresses | POST `/api/address_book/save_geocoded.php` on the legacy host | No exact example on checked master. Separate [#307](https://github.com/route4me/route4me-net-core/pull/307) fixes JSON string serialization; it does not supply an example. Mutating operation outside this guide. |
| 13 | Update addresses by areas (`/api.v5/.../areas` in ticket) | PUT `/addresses/update-by-areas` | No exact example on checked master; uses `UpdateAddressBookContactByAreas`. The ticket path alias is unverified. |
| 14 | Update addresses by areas (`/api/v5.0/.../update-by-areas` in ticket) | PUT `/addresses/update-by-areas` | Same SDK operation as row 13, not a second example implementation. Mutating operation outside this guide. |

The V4 selected-field search fixes in [#269](https://github.com/route4me/route4me-net-core/pull/269) and [#324](https://github.com/route4me/route4me-net-core/pull/324) apply to different methods and are not prerequisites for these GET examples. The inventory distinguishes existing source from pending pull requests; #229 remains partially addressed.

The focused hosted fixture invokes this compiled source with an in-memory message handler. It checks the actual method, host, path, bearer authentication, query escaping, lack of a body, typed response values, empty/null responses, error propagation, and rejection of invalid inputs or absent credentials. It never uses a live key, calls the service, or runs the existing examples.
