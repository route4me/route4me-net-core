# Read the V5 address-book group collection

`AddressBookContactsManagerV5.GetAddressBookGroups(out error)` and `GetAddressBookGroupsAsync()` perform one GET to `https://wh.route4me.com/modules/api/v5.0/address-book/groups`. Authentication uses the manager's API key in a bearer header. No body, filters, pagination, identifier or query credential is added. These methods do not create or change groups or contacts.

The return value is a `JObject` envelope. The published `results` array contains group objects with `group_id`, `group_name`, `group_color`, `group_icon`, integral `member_id` and an opaque `filter` object. The complete envelope, group fields and filter contents are retained, including unknown properties. This avoids narrowing filter contents into the legacy V4 filter model or converting the numeric member ID into its legacy string representation. No V4 method or model is changed.

Missing `results`, explicit null, and an empty array remain distinct. Invalid JSON, duplicate members, non-object roots, invalid `results`/row shapes and non-object non-null filters yield a `ResultResponse` reading error. HTTP and transport failures retain the existing SDK error convention. The reader does not invent an application-status enum or a complete server-error schema. It keeps ISO-looking strings as strings with `DateParseHandling.None`; numeric values retain standard Newtonsoft integer/double behavior, not arbitrary numeric spelling or precision guarantees. The JSON is materialized before the response owner is disposed.

`AddressBookGroupsExample.RunAsync(asynchronous)` is compiled with the existing example project and calls the actual methods. It reads `ROUTE4ME_API_KEY` and prints only `Returned address-book groups: N`. Missing/null results and failures print a generic unavailable message and return 1; a missing key returns 2 before any request. An empty array prints zero. No group names, identifiers, filters, raw replies or diagnostics are printed, and the count is only the number of returned entries.

To invoke the example deliberately, replace the example runner's `Main` in your own checkout with this entry point, keeping the example source in the project:

```csharp
private static async System.Threading.Tasks.Task<int> Main(string[] args)
{
    if (args.Length != 1 || (args[0] != "--read" && args[0] != "--read-async"))
    {
        Console.WriteLine("Usage: --read | --read-async");
        return 2;
    }
    return await Route4MeSDK.Examples.AddressBookGroupsExample.RunAsync(
        args[0] == "--read-async");
}
```

Set the key privately in the process environment and supply one of the explicit read flags as an application argument. Never put the key in command arguments or URLs. The repository's default runner is unchanged. Hosted tests invoke the compiled helper through an in-memory transport; they require no credentials or live service.

The [published address-book-group schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/address-book-group.json) establishes the production base, `/groups` GET, independent bearer authentication, `ResponseAll.results` and the group fields. The [cURL response capture](https://github.com/route4me/route4me-curl/blob/643121fcc1fec191296281da8d972f9c5e432346/API_5/Windows/AddressBookGroup/get_addressbook_groups_RESPONSE.json) has the same outer/row keys and field types. The [current official Python resource](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/address_book_v5.py) independently uses this exact operation. No alternate resource alias or live availability is claimed.

This addresses only the V5 group-list row of #184. Its filter, update and legacy search operations remain separate. The draft depends on #359 for GET response-owner disposal; never merge into that dependency branch. Retarget to master and rerun hosted checks after #359 merges, then complete ordinary review.
