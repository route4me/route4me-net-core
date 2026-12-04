# Update several address-book contacts with the same values

The existing `AddressBookContactsManagerV5.BatchUpdateAddressBookContact` and `BatchUpdateAddressBookContactAsync` methods, also exposed by `Route4MeManagerV5`, send PUT `https://wh.route4me.com/modules/api/v5.0/address-book/addresses/batch-update` with bearer authentication. `AddressBookContactMultiple` contains one flat `address_ids` array and the shared field values to apply to every selected contact. This is not an array of independent contact updates.

The historical `/api.v5/address-book/addresses/multiple` spelling in #184 is not established as an alias. Its cited [PHP method](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/AddressBook/AddressBook.php#L550) actually uses [ADDRESSES_BATCH_UPDATE](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/Enum/Endpoint.php#L163). The [official Python resource](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/address_book_v5.py) independently names the same production path. The [pinned public schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/address-book.json) documents the independent bearer option, flat `AddressButchUpdate` request, 200 `inline_response_200_1.results`, and 406 `Error406`.

## Deliberate runnable example

This command **updates account data**. Set `ROUTE4ME_API_KEY` securely in the environment, create your own local JSON file with explicit positive address IDs and all intended shared values, and run from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- address-book-batch-update request.json --update
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- address-book-batch-update request.json --update --async
```

The exact command is dispatched before the previous runner behavior. `address-book-batch-update --help` makes no request. Missing `--update`, invalid arguments, missing credentials, invalid IDs, or a request that cannot be sent unchanged fail before transport. No contacts are created, inferred, or selected automatically.

The current public DTO always emits `address_1`, `cached_lat`, `cached_lng`, `curbside_lat`, `curbside_lng`, and `address_stop_type`; several other null/default members are omitted. The example compares the input file with the actual SDK serialization and refuses any dropped/coerced/defaulted field, including omitted coordinates that would become zero. Explicit null is therefore accepted only where the existing serializer retains it. It rejects duplicate JSON members and unknown fields. Review the complete request before confirming an update; the SDK itself retains its existing request contract.

For illustration only, the structure is:

```json
{
  "address_ids": [42, 43],
  "address_1": "your deliberate shared address",
  "first_name": "your deliberate shared value",
  "cached_lat": 0,
  "cached_lng": 0,
  "curbside_lat": null,
  "curbside_lng": null,
  "address_stop_type": "DELIVERY"
}
```

Replace the IDs, coordinates, and other values with your actual intended changes. Zero coordinates are real values, not placeholders the example will omit. Every selected contact receives the same supplied values.

The command prints only `Returned updated contacts: N`, the length of the returned array. This is not a guarantee that every requested contact was changed. Null/missing results or errors print only an unavailable message, never a fabricated zero count. It does not print keys, input files, contact fields, raw replies, or diagnostic exceptions.

## Response compatibility and verification

The existing public return types remain `AddressBookContact[]` and `Tuple<AddressBookContact[], ResultResponse>`. The endpoint reader now accepts the documented `{ "results": [...] }` envelope in addition to the previously supported bare array. Both forms use the existing contact DTO resolver/normalization. No generic serializer or public DTO metadata changes. Bare `null`, empty/whitespace responses, and explicit `results: null` remain null; arrays (including `results: []`) remain arrays. Missing `results`, malformed envelopes and unsupported non-array results produce structured reading errors. Additional envelope metadata is ignored because the unchanged return type represents contacts only.

Non-success HTTP responses remain transport errors, including success-shaped JSON bodies. This patch is based on #373, which includes #332's HTTP-status correction and owns final response disposal. Retarget and retest on master after that dependency chain merges; do not merge this feature into a dependency branch.

The previous integration test creates contacts and reads them back after updating, but ignores the update response. The new hosted fixture covers the actual manager and facade methods in both modes, exact bearer/PUT/body/path contracts, documented and legacy responses, null/empty/error cases, ownership, and the exact compiled example. It uses synthetic in-memory transport only. This is the existing operation listed in #184/#176 and the corresponding example row in #237; unrelated operation rows stay independent.
