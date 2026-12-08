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

The OA parameter tables document header authentication and the resource paths. See the [admin](https://github.com/route4me/route4me-api-docs/blob/ef051caf7209e64e438d8a2287c1f4c816c63003/oa/source/includes/_admins.md), [participant](https://github.com/route4me/route4me-api-docs/blob/ef051caf7209e64e438d8a2287c1f4c816c63003/oa/source/includes/_participants.md) and [vendor](https://github.com/route4me/route4me-api-docs/blob/ef051caf7209e64e438d8a2287c1f4c816c63003/oa/source/includes/_vendors.md) references.
