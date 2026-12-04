using System;
using System.Reflection;

using Route4MeSDK.DataTypes.V5;

namespace Route4Me.CsvDispatchBenchmarks
{
    // Isolate header lookup, mapped-property reflection and field-type selection from CSV parsing and conversion.
    internal static class ColumnLookup
    {
        private static int FieldKind(PropertyInfo property) =>
            (int)Type.GetTypeCode(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType);

        internal static long PerCell(CsvInput input)
        {
            long value = 0;
            foreach (var row in input.Rows)
            {
                foreach (var header in input.Headers)
                {
                    var column = Array.IndexOf(input.Headers, header);
                    if (row[column].Length == 0) continue;
                    var property = typeof(AddressBookContact).GetProperty(input.Mapping[header]);
                    value += (column + 1) * FieldKind(property);
                }
            }
            return value;
        }

        internal static long PerFile(CsvInput input)
        {
            // Include the setup cost on every call. Replacing the mapping between files stays observable.
            var sourceColumns = new int[input.Headers.Length];
            var kinds = new int?[input.Headers.Length];
            for (var column = 0; column < sourceColumns.Length; column++)
                sourceColumns[column] = Array.IndexOf(input.Headers, input.Headers[column]);

            long value = 0;
            foreach (var row in input.Rows)
            {
                for (var column = 0; column < kinds.Length; column++)
                {
                    var source = sourceColumns[column];
                    if (row[source].Length == 0) continue;
                    // A blank cell in the SDK never resolves the mapped property.
                    if (!kinds[column].HasValue)
                        kinds[column] = FieldKind(typeof(AddressBookContact).GetProperty(input.Mapping[input.Headers[column]]));
                    value += (source + 1) * kinds[column].Value;
                }
            }
            return value;
        }
    }
}
