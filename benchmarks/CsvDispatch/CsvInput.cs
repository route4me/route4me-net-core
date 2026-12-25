using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.FastProcessing;

namespace Route4Me.CsvDispatchBenchmarks
{
    internal sealed class CsvInput : IDisposable
    {
        internal readonly string[] Headers;
        internal readonly Dictionary<string, string> Mapping;
        internal readonly string[][] Rows;
        internal string FileName { get; }

        internal CsvInput(int count, bool wide, bool invalid)
        {
            var fields = wide
                ? new[] { "Address1", "Color", "AddressAlias", "AddressZip", "ServiceTime", "AddressPriority", "CachedLat", "FirstName" }
                : new[] { "Address1", "Color" };
            Headers = fields.Select(field => field.ToLowerInvariant()).ToArray();
            Mapping = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var column = 0; column < fields.Length; column++) Mapping.Add(Headers[column], fields[column]);
            Rows = new string[count][];
            for (var row = 0; row < count; row++)
            {
                var address = "Café " + row.ToString(CultureInfo.InvariantCulture);
                var color = invalid ? "bad" : "336699";
                Rows[row] = wide
                    ? new[] { address, color, new string('a', 64), "12345678", "2", "7", "45.25", row % 2 == 0 ? "" : "Ada" }
                    : new[] { address, color };
            }

            FileName = Path.Combine(Path.GetTempPath(), "route4me-csv-" + Guid.NewGuid().ToString("N") + ".csv");
            try
            {
                using (var writer = new StreamWriter(FileName, false, new UTF8Encoding(false)))
                {
                    writer.WriteLine(string.Join(",", Headers));
                    foreach (var row in Rows) writer.WriteLine(string.Join(",", row));
                }
            }
            catch
            {
                File.Delete(FileName);
                throw;
            }
        }

        internal int Read(Action<AddressBookContact> observe = null)
        {
            var count = 0;
            var reader = new FastFileReading { csvObjectsChunkSize = 128 };
            reader.CsvFileChunkIsReady += (_, args) =>
            {
                count += args.CurrentChunk.Count;
                if (observe != null) foreach (var contact in args.CurrentChunk) observe(contact);
            };
            reader.readingChunksFromLargeCsvFile(FileName, out var error);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            return count;
        }

        internal void Validate(bool diagnostics, TextWriter destination, string[] mandatoryFields = null)
        {
            var validator = new FastValidateData(string.Empty)
            {
                CsvChunkSize = 128,
                MandatoryFields = mandatoryFields ?? new[] { "Color" },
                ConsoleWriteMessage = diagnostics
            };
            var previous = Console.Out;
            try
            {
                Console.SetOut(destination);
                validator.readLargeContactsCsvFile(FileName, out var error);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
            finally
            {
                Console.SetOut(previous);
            }
        }

        public void Dispose() => File.Delete(FileName);
    }
}
