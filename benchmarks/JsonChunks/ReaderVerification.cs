using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

using Route4MeSDK.FastProcessing;

namespace Route4Me.JsonChunkBenchmarks
{
    internal static class ReaderVerification
    {
        internal static async Task Run()
        {
            var checks = 0;
            foreach (var rows in new[] { 0, 1, 16, 17, 300, 601 })
            foreach (var width in new[] { 32, 1024 })
            foreach (var chunkSize in new[] { 1, 16, 300 })
            foreach (var retain in new[] { false, true })
            {
                using (var workload = ChunkWorkload.Create(rows, width, chunkSize, retain, verify: true))
                {
                    for (var repeat = 0; repeat < 2; repeat++)
                    {
                        var sync = workload.Run();
                        var asynchronous = await workload.RunAsync();
                        ChunkWorkload.Require(sync == asynchronous, "Sync/async consumer results differ.");
                        checks += 2;
                    }
                }
            }
            ChunkWorkload.Require(checks == 288, "The workload matrix changed.");

            var unicodeRow = "{\"ADDRESS\":\"Café 東京 🧭\"}";
            var cases = new[]
            {
                new InputCase("", Array.Empty<string>()),
                new InputCase(" \r\n\t", Array.Empty<string>()),
                new InputCase("[]", Array.Empty<string>()),
                new InputCase("{\"rows\":[]}", Array.Empty<string>()),
                new InputCase("{\"rows\":[{\"CITY\":\"missing\"},{\"ADDRESS\":null},{\"ADDRESS\":\"\"}," +
                    "{\"ADDRESS\":\" \",\"CITY\":\"\",\"STATE\":null,\"ZIP\":\"001\",\"ignored\":true}]}",
                    new[] { "{\"ADDRESS\":\"\"}", "{\"ADDRESS\":\" \",\"CITY\":\"\",\"ZIP\":\"001\"}" }),
                new InputCase("[{\"ZIP\":\"009\",\"ADDRESS\":\"first\"},{\"ADDRESS\":\"second\",\"STATE\":\"X\"}]",
                    new[] { "{\"ADDRESS\":\"first\",\"ZIP\":\"009\"}", "{\"ADDRESS\":\"second\",\"STATE\":\"X\"}" }),
                new InputCase("[" + unicodeRow + "]", new[] { unicodeRow }, new UTF8Encoding(true)),
                new InputCase("[" + unicodeRow + "]", new[] { unicodeRow }, Encoding.Unicode)
            };
            foreach (var useAsync in new[] { false, true })
            {
                for (var index = 0; index < cases.Length; index++)
                {
                    await VerifySuccess(cases[index], index % 2 + 1, useAsync);
                    checks++;
                }
                foreach (var chunkSize in new[] { 1, 2 })
                {
                    await VerifyMalformedInput(chunkSize, useAsync);
                    checks++;
                }
                await VerifyNoChunkHandlers(useAsync);
                await VerifyHandlerFailure(useAsync, HandlerFailure.Throw);
                await VerifyCompletionFailure(useAsync);
                checks += 3;
            }
            foreach (var failure in new[] { HandlerFailure.FaultedTask, HandlerFailure.YieldThenThrow, HandlerFailure.CanceledTask })
            {
                await VerifyHandlerFailure(true, failure);
                checks++;
            }
            ChunkWorkload.Require(checks == 317, "The complete verification count changed.");
            Console.WriteLine("Verified 317 public JSON chunk reads: 288 workload calls and 29 event/input controls.");
        }

        private static async Task VerifySuccess(InputCase input, int chunkSize, bool useAsync)
        {
            using (var file = new InputFile(input.Source, input.Encoding))
            {
                var expectedChunks = ChunkWorkload.ChunkRows(input.Rows, chunkSize);
                var reader = new FastFileReading { jsonObjectsChunkSize = chunkSize };
                var events = new List<string>();
                var expectedEvents = new List<string>();
                var retained = new List<FastFileReading.JsonFileChunkIsReadyArgs>();
                var count = 0;
                Action<FastFileReading.JsonFileChunkIsReadyArgs> first = args =>
                {
                    ChunkWorkload.Require(count < expectedChunks.Length && args.AddressesChunk == expectedChunks[count], "Success fixture text changed.");
                    ChunkWorkload.Require(!retained.Contains(args), "Event arguments were reused.");
                    retained.Add(args);
                    events.Add("first-start-" + count);
                };
                Action<FastFileReading.JsonFileChunkIsReadyArgs> second = args =>
                {
                    ChunkWorkload.Require(ReferenceEquals(args, retained[count]), "Subscribers did not receive the same chunk event.");
                    events.Add("second-start-" + count);
                };
                if (useAsync)
                {
                    reader.JsonFileChunkIsReady += (_, args) => throw new InvalidOperationException("Async reader raised sync chunk event.");
                    reader.JsonFileChunkIsReadyAsync += async args =>
                    {
                        first(args);
                        await Task.Yield();
                        events.Add("first-end-" + count);
                    };
                    reader.JsonFileChunkIsReadyAsync += async args =>
                    {
                        second(args);
                        await Task.Yield();
                        events.Add("second-end-" + count);
                        count++;
                    };
                }
                else
                {
                    reader.JsonFileChunkIsReadyAsync += args => throw new InvalidOperationException("Sync reader raised async chunk event.");
                    reader.JsonFileChunkIsReady += (sender, args) =>
                    {
                        ChunkWorkload.Require(ReferenceEquals(sender, reader), "Chunk sender changed.");
                        first(args);
                        events.Add("first-end-" + count);
                    };
                    reader.JsonFileChunkIsReady += (_, args) =>
                    {
                        second(args);
                        events.Add("second-end-" + count);
                        count++;
                    };
                }
                reader.JsonFileReadingIsDone += (sender, args) =>
                {
                    ChunkWorkload.Require(ReferenceEquals(sender, reader) && args.IsDone, "Completion event changed.");
                    events.Add("done");
                };
                await Read(reader, file.Path, useAsync);
                for (var index = 0; index < expectedChunks.Length; index++)
                {
                    expectedEvents.AddRange(new[] { "first-start-" + index, "first-end-" + index, "second-start-" + index, "second-end-" + index });
                    ChunkWorkload.Require(retained[index].AddressesChunk == expectedChunks[index], "Retained payload changed after later reads.");
                }
                expectedEvents.Add("done");
                ChunkWorkload.Require(events.SequenceEqual(expectedEvents), "Subscriber order, awaiting or completion changed.");
                file.AssertReleased();
            }
        }

        private static async Task VerifyMalformedInput(int chunkSize, bool useAsync)
        {
            using (var file = new InputFile("[{\"ADDRESS\":\"first\"},!"))
            {
                var reader = new FastFileReading { jsonObjectsChunkSize = chunkSize };
                var payloads = new List<string>();
                var done = 0;
                Subscribe(reader, useAsync, args => { payloads.Add(args.AddressesChunk); return Task.CompletedTask; });
                reader.JsonFileReadingIsDone += (_, args) => done++;
                var failure = await CaptureFailure(() => Read(reader, file.Path, useAsync));
                ChunkWorkload.Require(failure is JsonException, "Malformed input no longer reports its JSON failure.");
                ChunkWorkload.Require(done == 0, "Malformed input raised completion.");
                var expected = chunkSize == 1 ? new[] { "{\"rows\":[{\"ADDRESS\":\"first\"}]}" } : Array.Empty<string>();
                ChunkWorkload.Require(payloads.SequenceEqual(expected), "Partial delivery before a parse error changed.");
                file.AssertReleased();
            }
        }

        private static async Task VerifyNoChunkHandlers(bool useAsync)
        {
            using (var file = new InputFile("[{\"ADDRESS\":\"first\"},{\"ADDRESS\":\"second\"}]"))
            {
                var reader = new FastFileReading { jsonObjectsChunkSize = 1 };
                var done = 0;
                reader.JsonFileReadingIsDone += (_, args) =>
                {
                    ChunkWorkload.Require(args.IsDone, "Missing successful completion flag.");
                    done++;
                };
                await Read(reader, file.Path, useAsync);
                ChunkWorkload.Require(done == 1, "No-subscriber completion changed.");
                file.AssertReleased();
            }
        }

        private static async Task VerifyHandlerFailure(bool useAsync, HandlerFailure kind)
        {
            using (var file = new InputFile("[{\"ADDRESS\":\"first\"},{\"ADDRESS\":\"second\"}]"))
            using (var cancellation = new CancellationTokenSource())
            {
                var reader = new FastFileReading { jsonObjectsChunkSize = 1 };
                var expectedFailure = new InvalidOperationException("synthetic chunk handler failure");
                var events = new List<string>();
                string retained = null;
                Subscribe(reader, useAsync, args =>
                {
                    retained = args.AddressesChunk;
                    events.Add("first");
                    switch (kind)
                    {
                        case HandlerFailure.FaultedTask: return Task.FromException(expectedFailure);
                        case HandlerFailure.YieldThenThrow: return YieldThenThrow(expectedFailure);
                        case HandlerFailure.CanceledTask:
                            cancellation.Cancel();
                            return Task.FromCanceled(cancellation.Token);
                        default: throw expectedFailure;
                    }
                });
                Subscribe(reader, useAsync, args => { events.Add("second"); return Task.CompletedTask; });
                reader.JsonFileReadingIsDone += (_, args) => events.Add("done");
                var actual = await CaptureFailure(() => Read(reader, file.Path, useAsync));
                if (kind == HandlerFailure.CanceledTask)
                    ChunkWorkload.Require(actual is OperationCanceledException canceled && canceled.CancellationToken == cancellation.Token, "Handler cancellation changed.");
                else
                    ChunkWorkload.Require(ReferenceEquals(actual, expectedFailure), "Handler failure was swallowed or replaced.");
                ChunkWorkload.Require(events.SequenceEqual(new[] { "first" }), "A later handler or completion ran after a handler failed.");
                ChunkWorkload.Require(retained == "{\"rows\":[{\"ADDRESS\":\"first\"}]}", "Delivered failure-path payload changed.");
                file.AssertReleased();
            }
        }

        private static async Task VerifyCompletionFailure(bool useAsync)
        {
            using (var file = new InputFile("[{\"ADDRESS\":\"first\"},{\"ADDRESS\":\"second\"}]"))
            {
                var reader = new FastFileReading { jsonObjectsChunkSize = 1 };
                var expected = new InvalidOperationException("synthetic completion handler failure");
                var events = new List<string>();
                Subscribe(reader, useAsync, args => { events.Add(args.AddressesChunk); return Task.CompletedTask; });
                reader.JsonFileReadingIsDone += (_, args) => { events.Add("done-first"); throw expected; };
                reader.JsonFileReadingIsDone += (_, args) => events.Add("done-second");
                var actual = await CaptureFailure(() => Read(reader, file.Path, useAsync));
                ChunkWorkload.Require(ReferenceEquals(actual, expected), "Completion failure was swallowed or replaced.");
                ChunkWorkload.Require(events.SequenceEqual(new[]
                {
                    "{\"rows\":[{\"ADDRESS\":\"first\"}]}",
                    "{\"rows\":[{\"ADDRESS\":\"second\"}]}", "done-first"
                }), "Completion failure event order changed.");
                file.AssertReleased();
            }
        }

        private static void Subscribe(FastFileReading reader, bool useAsync, Func<FastFileReading.JsonFileChunkIsReadyArgs, Task> handler)
        {
            if (useAsync) reader.JsonFileChunkIsReadyAsync += handler;
            else reader.JsonFileChunkIsReady += (_, args) => handler(args).GetAwaiter().GetResult();
        }

        private static Task Read(FastFileReading reader, string path, bool useAsync)
        {
            if (useAsync) return reader.ReadingChunksFromLargeJsonFileAsync(path);
            reader.readingChunksFromLargeJsonFile(path);
            return Task.CompletedTask;
        }

        private static async Task<Exception> CaptureFailure(Func<Task> action)
        {
            try { await action(); }
            catch (Exception exception) { return exception; }
            throw new InvalidOperationException("Expected the read to fail.");
        }

        private static async Task YieldThenThrow(Exception failure)
        {
            await Task.Yield();
            throw failure;
        }

        private enum HandlerFailure { Throw, FaultedTask, YieldThenThrow, CanceledTask }

        private sealed class InputCase
        {
            public InputCase(string source, string[] rows, Encoding encoding = null)
            {
                Source = source;
                Rows = rows;
                Encoding = encoding;
            }
            public string Source { get; }
            public string[] Rows { get; }
            public Encoding Encoding { get; }
        }
    }
}
