# Read Operational Assessment account directories

Use `OperationalAssessmentDirectoryManager` with an OA administrator's key.
Its GET requests authenticate using the `x-api-key` header. Each method has an
asynchronous counterpart ending in `Async` that accepts a cancellation token.

| Directory | List | Filtered list | Item |
| --- | --- | --- | --- |
| Administrators | `GetAdmins()` | `GetActiveAdmins()` | `GetAdmin(id)` |
| Vendors | `GetVendors()` | `GetActiveVendors()` | `GetVendor(id)` |
| Participants | `GetPlainParticipants(offset, limit)` | `GetInactiveParticipants()` | `GetParticipant(id)` |

Results are complete JSON objects. Their `data` member holds an array for list
operations and an object for item reads. A participant offset or limit of zero
is sent explicitly. Passing null omits that parameter. Use raw IDs and let the
manager encode each ID as one path segment.

The compiled [example](DirectoryReadExample.cs) demonstrates all nine reads and
prints counts and availability. Its explicit parameters let the caller supply
the key and identifiers without storing them in source.

The public OA request schemas document header authentication and the resource paths. See the [admin](https://github.com/route4me/route4me-json-schemas/blob/3dedcaedcd8b23dd13637b8203d91e88a10e496d/oa/User_admin_info.json), [participant](https://github.com/route4me/route4me-json-schemas/blob/3dedcaedcd8b23dd13637b8203d91e88a10e496d/oa/User_participants_list.json) and [vendor](https://github.com/route4me/route4me-json-schemas/blob/3dedcaedcd8b23dd13637b8203d91e88a10e496d/oa/User_telematics_vendor_get.json) references.
