using Newtonsoft.Json.Linq;
using Route4MeSDK.DataTypes;
using Route4MeSDKLibrary.DataTypes;

namespace Route4Me.AddressSearchBenchmarks;

internal static class Verification
{
    private const string Warning = "Some of the properties have the wrong name";

    internal static void Run()
    {
        int calls = 0;
        foreach (int rows in new[] { 0, 1, 32, 256 })
        foreach (int fields in new[] { 1, 4, 8 })
        {
            var first = SearchInput.Create(rows, fields, false);
            var alternate = SearchInput.Create(rows, fields, true);
            foreach (var input in new[] { first, first, alternate, first })
            {
                CheckBoth(input, string.Empty, (contact, i) =>
                {
                    Require(contact.AddressId == 4294967300L + i, "64-bit identifier");
                    if (fields >= 4)
                    {
                        Require(contact.FirstName == $"Given {i}" && contact.LastName == $"Family {i}", "name columns");
                        Require(contact.AddressAlias == $"Contact Ω {i}", "alias");
                    }
                    else
                    {
                        Require(contact.FirstName == null && contact.LastName == null && contact.AddressAlias == null,
                            "unselected names");
                    }
                    if (fields == 8)
                    {
                        Require(contact.CachedLat == i + 0.25 && contact.VisitedCount == i, "numeric columns");
                        Require(contact.AddressCustomData is Dictionary<string, string> data && data.Count == 1 &&
                            data["tag"] == $"row-{i}", "custom data");
                        Require(contact.ScheduleBlacklist.SequenceEqual(new[] { $"day-{i}" }), "blacklist");
                    }
                    else
                    {
                        Require(contact.CachedLat == 0 && contact.VisitedCount == null &&
                            contact.AddressCustomData == null && contact.ScheduleBlacklist == null, "unselected values");
                    }
                });
                calls += 2;
            }
        }

        // Same name twice keeps the first value. An unknown column keeps its place and
        // distinct API/CLR aliases still write in wire order.
        CheckBoth(new SearchInput(new[] { "FirstName", "FirstName", "new_field", "last_name" },
            JArray.Parse("[['first','ignored',{'x':true},'last']]")), Warning,
            (c, _) => Require(c.FirstName == "first" && c.LastName == "last", "duplicate and unknown field positions"));
        CheckBoth(new SearchInput(new[] { "first_name", "FirstName", "address_id" },
            JArray.Parse("[['first','second',42]]")), string.Empty,
            (c, _) => Require(c.FirstName == "second" && c.AddressId == 42, "distinct aliases"));
        CheckBoth(new SearchInput(new[] { "address_custom_data", "schedule", "schedule_blacklist", "address_alias" },
            JArray.Parse("[[null,null,null,'after null']]")), string.Empty,
            (c, _) => Require(c.AddressCustomData == null && c.Schedule == null && c.ScheduleBlacklist == null &&
                c.AddressAlias == "after null", "null complex columns"));
        calls += 6;

        RetentionProbe.Exercise(false, 0, 3);
        RetentionProbe.Exercise(true, 0, 3);
        calls += 6;
        Require(calls == 108 && SearchTransport.Instance.Requests == calls, "total public requests");
        Console.WriteLine($"Verified {calls} public searches across the mapping matrix and compatibility controls.");
    }

    private static void CheckBoth(SearchInput input, string warning, Action<AddressBookContact, int> checkContact)
    {
        var transport = SearchTransport.Instance;
        int before = transport.Requests;
        var raw = transport.Search(input, out var contacts, out var error);
        transport.CheckRequest(before, input);
        CheckRaw(input, raw);
        CheckContacts(input, contacts, error, warning, checkContact);

        before = transport.Requests;
        var asyncResult = transport.SearchAsync(input).GetAwaiter().GetResult();
        transport.CheckRequest(before, input);
        CheckRaw(input, asyncResult.Item1);
        CheckContacts(input, asyncResult.Item2, asyncResult.Item3, warning, checkContact);

        var decoded = input.Decode();
        CheckRaw(input, decoded);
        var mapped = AddressSearchBenchmarks.Map(decoded, out var mapError);
        CheckContacts(input, mapped, mapError, warning, checkContact);
    }

    private static void CheckRaw(SearchInput input, SearchAddressBookLocationResponse raw)
    {
        Require(raw != null && raw.Total == input.Rows.Count, "raw total");
        Require(raw.Fields.SequenceEqual(input.Fields), "raw field order");
        Require(JToken.DeepEquals(input.Rows, JArray.FromObject(raw.Results)), "raw row values and order");
    }

    private static void CheckContacts(SearchInput input, List<AddressBookContact> contacts, string actualError,
        string expectedError, Action<AddressBookContact, int> checkContact)
    {
        Require(actualError == expectedError, $"error text [{actualError}]");
        Require(contacts != null && contacts.Count == input.Rows.Count, "contact count");
        for (int i = 0; i < contacts.Count; i++) checkContact(contacts[i], i);
    }

    private static void Require(bool condition, string fact)
    {
        if (!condition) throw new InvalidOperationException($"Address search verification failed for {fact}.");
    }
}
