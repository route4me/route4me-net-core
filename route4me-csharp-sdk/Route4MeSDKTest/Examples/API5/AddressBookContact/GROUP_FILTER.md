# Read contacts matching address-book group rules

`AddressBookContactsManagerV5.FilterAddressBookContactsByGroupRules` and its async counterpart send a read-only POST to `https://wh.route4me.com/modules/api/v5.0/address-book/groups/filter/all`. Authentication uses the bearer header, not a URL credential. This returns **contacts matching rules**, not group definitions. The independent group-list operation is tracked in #380; legacy V4 methods remain unchanged.

The contract is the [pinned public schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/address-book-group.json), corroborated by the official [Python method](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/address_book_v5.py) and [cURL response capture](https://github.com/route4me/route4me-curl/blob/643121fcc1fec191296281da8d972f9c5e432346/API_5/Windows/AddressBookGroup/get_addressbook_by_group_RESPONSE.json). No alternate path or live availability is asserted.

## Run the example

Set `ROUTE4ME_API_KEY` securely in the environment. Create a local JSON request file with your deliberate criteria, then run from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- address-book-group-filter request.json all
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- address-book-group-filter request.json routed --async
```

The third argument must be `all`, `routed`, or `unrouted`. `address-book-group-filter --help` needs no credentials and makes no request. This exact command is dispatched before the existing example runner; unrelated commands keep their previous behavior. The example file is compiled into both the real runner and the offline fixture.

A synthetic request illustrating the documented rule structure is:

```json
{
  "rules": {
    "condition": "AND",
    "rules": [
      { "id": "address_alias", "field": "address_alias", "type": "string", "input": "text", "operator": "contains", "value": "example-only" }
    ],
    "valid": true
  },
  "fields": ["address_id", "address_alias"]
}
```

Choose criteria appropriate to your account. The example performs no update, does not manufacture sample contacts, and prints only `Returned address-book contacts: N`. That is the length of the returned `results` array, not proof that every contact or page was returned. Missing/null results and HTTP/reading failures print a generic unavailable message; they never appear as an empty successful result. Invalid arguments, missing keys, unreadable files, duplicate JSON members, trailing content, or a missing/non-object `rules` field fail before transport. No request, response, filename, account value, or exception is printed.

## Public methods and JSON handling

Pass a `JObject` containing an explicit `rules` object. The optional `display` argument accepts only `all`, `routed`, `unrouted`, or null (omitted); no additional query defaults are inserted. The SDK does not mutate the input and sends its JSON body without dropping optional or unknown properties. It validates the outer rules/display contract, not the service's rule grammar. Optional `bounding_box`, `fields`, and `order_by` stay caller-controlled. The schema labels `order_by` as an object but illustrates an array of arrays, also present in the cURL request capture; keeping the body as JSON avoids inventing a restrictive model or silently changing either shape.

The returned `JObject` preserves the complete envelope, including `results`, `total`, `fields`, nested custom data, schedules, and unknown contact/envelope fields. Missing and explicit null remain distinct. Present non-null `results` must be an array of objects; malformed JSON, duplicate members, non-object roots, and trailing content produce a structured `ResultResponse` reading error. HTTP errors keep the SDK's existing transport error convention, even when the body looks like a successful contact list.

The response reader and example input reader disable automatic date parsing, so ISO-looking strings remain strings. Numeric tokens use standard Newtonsoft semantics; this is not a promise of byte-for-byte JSON or arbitrary decimal precision. Callers constructing their own `JObject` control its token types (use `DateParseHandling.None` when string preservation matters).

This patch is based on #373, which includes #332's write-response error handling and adds final response-owner disposal. Request content is owned by these new methods, and returned JSON remains usable after the response is disposed. Retarget and retest on master after the dependency chain merges; do not merge this feature into a dependency branch. Hosted CI builds the runnable example and exercises only synthetic in-memory requests. No live service, credentials, or benchmark execution is needed.
