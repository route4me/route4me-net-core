using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

using Route4MeSDK.FastProcessing;

namespace Route4Me.CsvDispatchBenchmarks
{
    internal static class Verification
    {
        internal static void Run()
        {
            var originalMapping = FastFileReading.csvAddressMapping;
            var originalCulture = CultureInfo.CurrentCulture;
            var scenarios = 0;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                foreach (var rows in new[] { 0, 1, 17, 130 })
                    foreach (var wide in new[] { false, true })
                        foreach (var invalid in new[] { false, true })
                        {
                            using (var input = new CsvInput(rows, wide, invalid))
                            {
                                FastFileReading.csvAddressMapping = input.Mapping;
                                CheckImport(input, wide, invalid);
                                CheckValidation(input, invalid);
                                CheckLookup(input);
                                scenarios++;
                            }
                        }

                CheckMutableMapping();
                CheckHeaderError();
                CheckChangesBetweenChunks();
                CheckDiagnosticOrder();
            }
            finally
            {
                FastFileReading.csvAddressMapping = originalMapping;
                CultureInfo.CurrentCulture = originalCulture;
            }
            Require(scenarios == 16, "Incomplete input matrix.");
            Console.WriteLine("Verified 16 CSV workload combinations, mutable mappings and header errors.");
        }

        private static void CheckImport(CsvInput input, bool wide, bool invalid)
        {
            var seen = 0;
            var reported = input.Read(contact =>
            {
                Require(contact.Address1 == "Café " + seen, "Address value or order changed.");
                Require(contact.Color == (invalid ? "bad" : "336699"), "Color conversion changed.");
                if (wide)
                {
                    Require(contact.AddressAlias == new string('a', 59) && contact.AddressZip == "12345", "String truncation changed.");
                    Require(contact.AddressPriority == 7 && contact.ServiceTime == 120 && contact.CachedLat == 45.25,
                        "Numeric conversions changed.");
                    Require(contact.FirstName == (seen % 2 == 0 ? null : "Ada"), "Blank string handling changed.");
                }
                seen++;
            });
            Require(reported == input.Rows.Length && seen == reported, "Reader row count changed.");
        }

        private static void CheckValidation(CsvInput input, bool invalid)
        {
            using (var log = new StringWriter(CultureInfo.InvariantCulture))
            {
                input.Validate(false, log);
                Require(log.ToString().Length == 0, "Disabled diagnostics wrote messages.");
                input.Validate(true, log);
                var lines = log.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
                if (!invalid) Require(lines.Length == 0, "Valid data produced warnings.");
                else
                {
                    var expected = input.Rows.Select(row => "Wrong Color: bad in the address: " + row[0] +
                        ". Error: The color value is wrong: bad");
                    // Packages may be validated in parallel. Compare multiplicity across packages.
                    var messages = lines.Where(line => line != "===================================").OrderBy(line => line, StringComparer.Ordinal);
                    Require(messages.SequenceEqual(expected.OrderBy(line => line, StringComparer.Ordinal)), "Validation messages changed.");
                    Require(lines.Length == input.Rows.Length * 2, "Missing or duplicated diagnostics.");
                    if (input.Rows.Length == 1) Require(lines[0] == expected.Single(), "Warning order changed.");
                }
            }
        }

        private static void CheckLookup(CsvInput input)
        {
            // The expected column kinds follow the public contact model in the fixture's exact header order.
            var kinds = new[] { TypeCode.String, TypeCode.String, TypeCode.String, TypeCode.String,
                TypeCode.Int64, TypeCode.Int32, TypeCode.Double, TypeCode.String };
            long expected = 0;
            foreach (var row in input.Rows)
                for (var i = 0; i < row.Length; i++)
                    if (row[i].Length != 0) expected += (i + 1) * (int)kinds[i];
            Require(ColumnLookup.PerCell(input) == expected && ColumnLookup.PerFile(input) == expected,
                "Column resolution disagrees with the expected types.");
        }

        private static void CheckMutableMapping()
        {
            using (var input = new CsvInput(1, false, true))
            {
                FastFileReading.csvAddressMapping = input.Mapping;
                input.Read(contact => Require(contact.Color == "bad", "Original mapping was ignored."));
                input.Mapping["color"] = "FirstName";
                input.Read(contact => Require(contact.FirstName == "bad" && contact.Color == null, "Changed mapping was ignored."));
                using (var log = new StringWriter())
                {
                    input.Validate(true, log, new[] { "Color" });
                    Require(log.ToString().Length == 0, "Updated mapping left a stale validation value.");
                }
                input.Mapping["color"] = "ServiceTime";
                var expected = (int)TypeCode.String + 2 * (int)TypeCode.Int64;
                Require(ColumnLookup.PerCell(input) == expected && ColumnLookup.PerFile(input) == expected,
                    "The lookup model reused an earlier file's mapping.");
                input.Mapping["color"] = "MissingProperty";
                input.Rows[0][1] = "";
                Require(ColumnLookup.PerCell(input) == (int)TypeCode.String && ColumnLookup.PerFile(input) == (int)TypeCode.String,
                    "A blank model cell tried to resolve an unmapped property.");
            }
        }

        private static void CheckChangesBetweenChunks()
        {
            using (var input = new CsvInput(2, false, true))
            {
                FastFileReading.csvAddressMapping = input.Mapping;
                var reader = new FastFileReading { csvObjectsChunkSize = 1 };
                var seen = 0;
                reader.CsvFileChunkIsReady += (_, args) =>
                {
                    var contact = args.CurrentChunk.Single();
                    if (seen++ == 0)
                    {
                        Require(contact.Color == "bad", "Initial chunk mapping changed.");
                        input.Mapping["color"] = "FirstName";
                    }
                    else Require(contact.FirstName == "bad" && contact.Color == null, "Chunk callback mapping change was lost.");
                };
                reader.readingChunksFromLargeCsvFile(input.FileName, out var error);
                Require(string.IsNullOrEmpty(error) && seen == 2, "Unexpected chunks after a mapping change.");
            }
        }

        private static void CheckDiagnosticOrder()
        {
            using (var input = new CsvInput(1, true, true))
            {
                FastFileReading.csvAddressMapping = input.Mapping;
                input.Rows[0][3] = "bad";
                File.WriteAllLines(input.FileName, new[] { string.Join(",", input.Headers), string.Join(",", input.Rows[0]) });
                const string color = "Wrong Color: bad in the address: Café 0. Error: The color value is wrong: bad";
                const string zip = "Wrong AddressZip: bad in the address: Café 0. Error: The zip code is wrong: bad";
                foreach (var fields in new[] { new[] { "Color", "AddressZip" }, new[] { "AddressZip", "Color" } })
                {
                    using (var log = new StringWriter())
                    {
                        input.Validate(true, log, fields);
                        var lines = log.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
                        var expected = fields.Select(field => field == "Color" ? color : zip).Concat(new[] { "===================================" });
                        Require(lines.SequenceEqual(expected), "Validation ignored configured warning order.");
                    }
                }
            }
        }

        private static void CheckHeaderError()
        {
            using (var input = new CsvInput(1, false, false))
            {
                FastFileReading.csvAddressMapping = new Dictionary<string, string>(input.Mapping);
                FastFileReading.csvAddressMapping.Remove("color");
                FastFileReading.csvAddressMapping.Add("COLOR", "Color");
                var reader = new FastFileReading();
                reader.CsvFileChunkIsReady += (_, args) => throw new InvalidOperationException("Invalid header yielded a chunk.");
                reader.readingChunksFromLargeCsvFile(input.FileName, out var error);
                Require(error == "CSV file header color is not specified in the CSV address mapping.", "Header error changed.");
            }
        }

        private static void Require(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }
    }
}
