using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Route4MeSDK.FastProcessing;

namespace Route4Me.JsonChunkBenchmarks
{
    internal sealed class ChunkWorkload : IDisposable
    {
        private readonly InputFile _input;
        private readonly int _chunkSize;
        private readonly bool _retain;
        private readonly string[] _expected;
        private readonly List<string> _retained = new List<string>();
        private readonly List<FastFileReading.JsonFileChunkIsReadyArgs> _args = new List<FastFileReading.JsonFileChunkIsReadyArgs>();
        private int _chunks;
        private int _done;
        private long _characters;

        private ChunkWorkload(InputFile input, int chunkSize, bool retain, string[] expected)
        {
            _input = input;
            _chunkSize = chunkSize;
            _retain = retain;
            _expected = expected;
        }

        public static ChunkWorkload Create(int rows, int padding, int chunkSize, bool retain, bool verify)
        {
            var sourceRows = new List<string>();
            var outputRows = new List<string>();
            for (var index = 0; index < rows; index++)
            {
                var number = index.ToString("D4", CultureInfo.InvariantCulture);
                var address = number + " Main \"quoted\" \\ lane /\r\n\t\b\f\0 Café 東京 🧭 " + new string('x', padding);
                var city = index % 3 == 0 ? null : "city-" + number + " München";
                var state = index % 2 == 0 ? "" : "state-" + number;
                var zip = "00" + number;
                // Input order, whitespace and an unknown field differ from the exact expected output.
                sourceRows.Add("{ \"ZIP\": " + Quote(zip) + ", \"unused\": 7, \"STATE\": " + Quote(state) +
                    ", \"ADDRESS\": " + Quote(address) + ", \"CITY\": " + Quote(city) + " }");
                outputRows.Add("{\"ADDRESS\":" + Quote(address) + (city == null ? "" : ",\"CITY\":" + Quote(city)) +
                    ",\"STATE\":" + Quote(state) + ",\"ZIP\":" + Quote(zip) + "}");
            }
            var input = new InputFile("{\"rows\":[\n" + string.Join(",\n", sourceRows) + "\n]}");
            return new ChunkWorkload(input, chunkSize, retain, verify ? ChunkRows(outputRows, chunkSize) : null);
        }

        public long Run()
        {
            var reader = PrepareReader();
            reader.JsonFileChunkIsReady += (_, args) => Accept(args);
            reader.readingChunksFromLargeJsonFile(_input.Path);
            VerifyResult();
            return _characters;
        }

        public async Task<long> RunAsync()
        {
            var reader = PrepareReader();
            reader.JsonFileChunkIsReadyAsync += args =>
            {
                Accept(args);
                return Task.CompletedTask;
            };
            await reader.ReadingChunksFromLargeJsonFileAsync(_input.Path).ConfigureAwait(false);
            VerifyResult();
            return _characters;
        }

        private FastFileReading PrepareReader()
        {
            _retained.Clear();
            _args.Clear();
            _chunks = 0;
            _done = 0;
            _characters = 0;
            var reader = new FastFileReading { jsonObjectsChunkSize = _chunkSize };
            reader.JsonFileReadingIsDone += (sender, args) =>
            {
                if (_expected != null)
                {
                    Require(ReferenceEquals(sender, reader), "Completion sender changed.");
                    Require(args.IsDone && _chunks == _expected.Length, "Completion preceded the final chunk.");
                }
                _done++;
            };
            return reader;
        }

        private void Accept(FastFileReading.JsonFileChunkIsReadyArgs args)
        {
            if (_expected != null)
            {
                Require(_done == 0 && _chunks < _expected.Length, "Unexpected chunk after completion.");
                Require(args.AddressesChunk == _expected[_chunks], "Chunk text, escaping or row order changed.");
                Require(!_args.Contains(args), "An earlier chunk event argument was reused.");
                _args.Add(args);
                for (var index = 0; index < _retained.Count; index++)
                    Require(_retained[index] == _expected[index], "A retained earlier payload changed.");
            }
            _chunks++;
            _characters += args.AddressesChunk.Length;
            if (_retain) _retained.Add(args.AddressesChunk);
        }

        private void VerifyResult()
        {
            if (_expected == null) return;
            Require(_done == 1 && _chunks == _expected.Length, "Chunk/completion count changed.");
            Require(_characters == _expected.Sum(chunk => (long)chunk.Length), "Consumer result changed.");
            Require(_retained.Count == (_retain ? _expected.Length : 0), "Retention mode changed.");
            for (var index = 0; index < _args.Count; index++)
                Require(_args[index].AddressesChunk == _expected[index], "Earlier event payload changed after completion.");
            _input.AssertReleased();
        }

        internal static string[] ChunkRows(IEnumerable<string> rows, int size)
        {
            var values = rows.ToArray();
            var chunks = new List<string>();
            for (var index = 0; index < values.Length; index += size)
                chunks.Add("{\"rows\":[" + string.Join(",", values.Skip(index).Take(size)) + "]}");
            return chunks.ToArray();
        }

        // Independent JSON string oracle: no SDK serializer constructs expected strings.
        internal static string Quote(string value)
        {
            if (value == null) return "null";
            var result = new StringBuilder("\"");
            foreach (var character in value)
            {
                switch (character)
                {
                    case '"': result.Append("\\\""); break;
                    case '\\': result.Append("\\\\"); break;
                    case '\b': result.Append("\\b"); break;
                    case '\f': result.Append("\\f"); break;
                    case '\n': result.Append("\\n"); break;
                    case '\r': result.Append("\\r"); break;
                    case '\t': result.Append("\\t"); break;
                    default:
                        if (character < ' ') result.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        else result.Append(character);
                        break;
                }
            }
            return result.Append('"').ToString();
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        public void Dispose() => _input.Dispose();
    }

    internal sealed class InputFile : IDisposable
    {
        private readonly string _directory;
        public string Path { get; }

        public InputFile(string source, Encoding encoding = null)
        {
            _directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "route4me-json-chunks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            Path = System.IO.Path.Combine(_directory, "input.json");
            File.WriteAllText(Path, source, encoding ?? new UTF8Encoding(false));
        }

        public void AssertReleased()
        {
            using (File.Open(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        public void Dispose()
        {
            File.Delete(Path);
            Directory.Delete(_directory);
        }
    }
}
