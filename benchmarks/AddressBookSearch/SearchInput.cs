using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Route4MeSDK;
using Route4MeSDK.QueryTypes;
using Route4MeSDKLibrary.DataTypes;

namespace Route4Me.AddressSearchBenchmarks;

internal sealed class SearchInput
{
    internal SearchInput(string[] fields, JArray rows)
    {
        Fields = fields;
        Rows = rows;
        Parameters = new AddressBookParameters { Fields = string.Join(",", fields) };
        var json = new JObject
        {
            ["total"] = rows.Count,
            ["fields"] = new JArray(fields),
            ["results"] = rows.DeepClone()
        };
        Bytes = Encoding.UTF8.GetBytes(json.ToString(Formatting.None));
    }

    internal string[] Fields { get; }
    internal JArray Rows { get; }
    internal AddressBookParameters Parameters { get; }
    internal byte[] Bytes { get; }

    internal SearchAddressBookLocationResponse Decode()
    {
        using var stream = new MemoryStream(Bytes, writable: false);
        return stream.ReadObjectNew<SearchAddressBookLocationResponse>();
    }

    internal static SearchInput Create(int rowCount, int fieldCount, bool alternate)
    {
        string[] api = { "address_id", "first_name", "last_name", "address_alias", "cached_lat",
            "visited_count", "address_custom_data", "schedule_blacklist" };
        string[] clr = { "AddressId", "FirstName", "LastName", "AddressAlias", "CachedLat",
            "VisitedCount", "AddressCustomData", "ScheduleBlacklist" };
        var indices = Enumerable.Range(0, fieldCount).ToArray();
        if (alternate) Array.Reverse(indices);
        var fields = indices.Select(i => (alternate ? clr : api)[i]).ToArray();
        var rows = new JArray();
        for (int i = 0; i < rowCount; i++)
        {
            JToken[] values =
            {
                4294967300L + i, $"Given {i}", $"Family {i}", $"Contact Ω {i}", i + 0.25, i,
                new JObject { ["tag"] = $"row-{i}" }, new JArray($"day-{i}")
            };
            rows.Add(new JArray(indices.Select(index => values[index])));
        }

        return new SearchInput(fields, rows);
    }
}
