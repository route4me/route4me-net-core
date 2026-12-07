using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK.FastProcessing;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class BulkGeocodingJsonTests
    {
        [TestCase(false, 199, TestName = "BulkJson_sync_199")]
        [TestCase(true, 199, TestName = "BulkJson_async_199")]
        [TestCase(false, 200, TestName = "BulkJson_sync_200")]
        [TestCase(true, 200, TestName = "BulkJson_async_200")]
        [TestCase(false, 201, TestName = "BulkJson_sync_201")]
        [TestCase(true, 201, TestName = "BulkJson_async_201")]
        public async Task FileBatchesKeepOrderAndFinishAfterTheFinalResponse(bool asynchronous, int count)
        {
            using (var input = new JsonInput(count))
            {
                var exchange = new FakeExchange(count);
                var bulk = CreateBulk(exchange);
                // The public JSON file paths currently use 200, independently of this property.
                bulk.JsonChunkSize = 17;
                var finished = 0;
                var finishedBeforeResponse = new List<int>();
                var completionFlags = new List<bool>();
                var received = new List<string>();
                exchange.BeforeFinalResponse = () => finishedBeforeResponse.Add(finished);
                bulk.AddressesChunkGeocoded += (_, args) =>
                {
                    exchange.Trace.Add("chunk:" + exchange.StorageId);
                    received.AddRange(args.lsAddressesChunkGeocoded.Select(item => item.GeocodedAddress.AddressString));
                };
                bulk.GeocodingIsFinished += (_, args) =>
                {
                    finished++;
                    completionFlags.Add(args.isFinished && exchange.FinalResponseDelivered);
                    exchange.Trace.Add("finished");
                };

                await ReadFile(bulk, exchange, input.Path, asynchronous);

                Assert.That(exchange.CallbackFailure, Is.Null);
                var sizes = count == 201 ? new[] { 200, 1 } : new[] { count };
                Assert.That(exchange.Uploads.Select(chunk => chunk.Length), Is.EqualTo(sizes));
                Assert.That(exchange.Uploads.SelectMany(chunk => chunk), Is.EqualTo(input.Addresses));
                Assert.That(received, Is.EqualTo(input.Addresses));
                Assert.That(finishedBeforeResponse, Is.EqualTo(sizes.Select(_ => 0)));
                Assert.That(finished, Is.EqualTo(1));
                Assert.That(completionFlags, Is.EqualTo(new[] { true }));
                Assert.That(exchange.Trace.Last(), Is.EqualTo("finished"));
                Assert.That(exchange.DisconnectCalls, Is.Zero);
                Assert.That(exchange.CloseCalls, Is.EqualTo(sizes.Length));
                Assert.That(exchange.SyncUploads, Is.EqualTo(asynchronous ? 0 : sizes.Length));
                Assert.That(exchange.AsyncUploads, Is.EqualTo(asynchronous ? sizes.Length : 0));
                for (var index = 1; index <= sizes.Length; index++)
                {
                    var id = "fixture-" + index;
                    var disconnect = exchange.Trace.IndexOf("disconnect:" + id);
                    var chunk = exchange.Trace.IndexOf("chunk:" + id);
                    var close = exchange.Trace.IndexOf("close:" + id);
                    Assert.That(disconnect, Is.GreaterThanOrEqualTo(0));
                    Assert.That(chunk, Is.GreaterThan(disconnect));
                    Assert.That(close, Is.GreaterThan(chunk));
                }
            }
        }

        [TestCase(false, TestName = "BulkJson_sync_rejected_upload")]
        [TestCase(true, TestName = "BulkJson_async_rejected_upload")]
        public async Task RejectedUploadReturnsWithoutDownloadOrGeocodingCompletion(bool asynchronous)
        {
            using (var input = new JsonInput(1))
            {
                var exchange = new FakeExchange(1) { RejectUpload = true };
                var bulk = CreateBulk(exchange);
                var chunks = 0;
                var finished = 0;
                bulk.AddressesChunkGeocoded += (_, args) => chunks++;
                bulk.GeocodingIsFinished += (_, args) => finished++;

                await ReadFile(bulk, exchange, input.Path, asynchronous);

                Assert.That(exchange.Uploads.SelectMany(chunk => chunk), Is.EqualTo(input.Addresses));
                Assert.That(exchange.SyncUploads, Is.EqualTo(asynchronous ? 0 : 1));
                Assert.That(exchange.AsyncUploads, Is.EqualTo(asynchronous ? 1 : 0));
                Assert.That(exchange.Subscriptions, Is.Zero);
                Assert.That(exchange.Trace, Is.Empty);
                Assert.That(chunks, Is.Zero);
                Assert.That(finished, Is.Zero);
                Assert.That(exchange.CloseCalls, Is.Zero);
                Assert.That(exchange.DisconnectCalls, Is.Zero);
            }
        }

        [Test]
        public void WaitsForDeferredFinalResponseBeforeReturning()
        {
            using (var input = new JsonInput(1))
            {
                var exchange = new FakeExchange(1);
                var bulk = CreateBulk(exchange);
                Action deliverReply = null;
                exchange.DeferFinalResponse = deliver => Volatile.Write(ref deliverReply, deliver);
                var returned = 0;
                var chunks = 0;
                var finished = 0;
                var prematureCompletion = 0;
                Exception failure = null;
                bulk.AddressesChunkGeocoded += (_, args) => Interlocked.Increment(ref chunks);
                bulk.GeocodingIsFinished += (_, args) =>
                {
                    if (!exchange.FinalResponseDelivered) Interlocked.Increment(ref prematureCompletion);
                    Interlocked.Increment(ref finished);
                };
                var worker = new Thread(() =>
                {
                    try
                    {
                        bulk.UploadAndGeocodeLargeJsonFile(input.Path);
                    }
                    catch (Exception error)
                    {
                        failure = error;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref returned, 1);
                    }
                })
                {
                    IsBackground = true
                };
                worker.Start();
                try
                {
                    Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref deliverReply) != null ||
                        Volatile.Read(ref returned) != 0, TimeSpan.FromSeconds(10)), Is.True);
                    Assert.That(Volatile.Read(ref deliverReply), Is.Not.Null, "The SDK did not request the final reply.");
                    // This dedicated synchronous worker has no test-side wait. After Emit returns,
                    // it must either enter the SDK's managed wait or return without the response.
                    // Observe that state, not an arbitrary period during which the task seems pending.
                    Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref returned) != 0 ||
                        (worker.ThreadState & ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(10)), Is.True);
                    Assert.That(Volatile.Read(ref returned), Is.Zero, "The public operation returned before its final reply.");
                    Assert.That(Volatile.Read(ref chunks), Is.Zero);
                    Assert.That(Volatile.Read(ref finished), Is.Zero);
                    Assert.That(exchange.FinalResponseDelivered, Is.False);

                    // Deliver from this thread only after the SDK worker is actually waiting.
                    deliverReply();
                    Assert.That(worker.Join(TimeSpan.FromSeconds(10)), Is.True, "The final reply did not release the operation.");
                    Assert.That(failure, Is.Null);
                    Assert.That(exchange.CallbackFailure, Is.Null);
                    Assert.That(Volatile.Read(ref chunks), Is.EqualTo(1));
                    Assert.That(Volatile.Read(ref finished), Is.GreaterThan(0));
                    Assert.That(Volatile.Read(ref prematureCompletion), Is.Zero);
                    Assert.That(exchange.FinalResponseDelivered, Is.True);
                }
                finally
                {
                    if (worker.IsAlive)
                    {
                        exchange.Abort();
                        worker.Join(TimeSpan.FromSeconds(2));
                    }
                }
            }
        }

        private static async Task ReadFile(FastBulkGeocoding bulk, FakeExchange exchange, string path, bool asynchronous)
        {
            // Run even the synchronous entry point inside the bounded operation.
            var operation = Task.Run(async () =>
            {
                if (asynchronous) await bulk.UploadAndGeocodeLargeJsonFileAsync(path);
                else bulk.UploadAndGeocodeLargeJsonFile(path);
            });
            if (await Task.WhenAny(operation, Task.Delay(TimeSpan.FromSeconds(10))) != operation)
            {
                exchange.Abort();
                await Task.WhenAny(operation, Task.Delay(TimeSpan.FromSeconds(2)));
                Assert.Fail("The synthetic geocoding exchange did not finish within its deadline.");
            }
            await operation;
        }

        private static FastBulkGeocoding CreateBulk(FakeExchange exchange)
        {
            var socketType = typeof(FastBulkGeocoding).Assembly.GetType("Route4MeSDK.FastProcessing.BulkGeocodingSocket", true);
            var socketConstructor = socketType.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Action<string, Action<object>>), typeof(Action<string, object[]>), typeof(Action), typeof(Action) }, null);
            Assert.That(socketConstructor, Is.Not.Null);
            var socket = socketConstructor.Invoke(new object[]
            {
                new Action<string, Action<object>>(exchange.Subscribe),
                new Action<string, object[]>(exchange.Emit),
                new Action(exchange.Disconnect),
                new Action(exchange.Close)
            });
            var constructor = typeof(FastBulkGeocoding).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[]
                {
                    typeof(string),
                    typeof(Func<string, UploadAddressesToTemporaryStorageResponse>),
                    typeof(Func<string, Task<Tuple<UploadAddressesToTemporaryStorageResponse, string>>>),
                    socketType
                }, null);
            Assert.That(constructor, Is.Not.Null);
            return (FastBulkGeocoding)constructor.Invoke(new object[]
            {
                string.Empty,
                new Func<string, UploadAddressesToTemporaryStorageResponse>(exchange.Upload),
                new Func<string, Task<Tuple<UploadAddressesToTemporaryStorageResponse, string>>>(exchange.UploadAsync),
                socket
            });
        }

        private sealed class JsonInput : IDisposable
        {
            public string Path { get; }
            public string[] Addresses { get; }

            public JsonInput(int count)
            {
                Addresses = Enumerable.Range(0, count).Select(index => "Synthetic address " + index).ToArray();
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "route4me-bulk-json-" + Guid.NewGuid().ToString("N") + ".json");
                var rows = new JArray(Addresses.Select(address => new JObject { ["ADDRESS"] = address }));
                File.WriteAllText(Path, new JObject { ["rows"] = rows }.ToString(Formatting.None));
            }

            public void Dispose() => File.Delete(Path);
        }

        private sealed class FakeExchange
        {
            private readonly int _totalAddresses;
            private readonly Dictionary<string, List<Action<object>>> _handlers = new Dictionary<string, List<Action<object>>>();
            private string[] _current;

            public FakeExchange(int totalAddresses)
            {
                _totalAddresses = totalAddresses;
            }

            public List<string[]> Uploads { get; } = new List<string[]>();
            public List<string> Trace { get; } = new List<string>();
            public bool RejectUpload { get; set; }
            public Action BeforeFinalResponse { get; set; }
            public Action<Action> DeferFinalResponse { get; set; }
            public string StorageId { get; private set; }
            public bool FinalResponseDelivered { get; private set; }
            public Exception CallbackFailure { get; private set; }
            public int Subscriptions { get; private set; }
            public int SyncUploads { get; private set; }
            public int AsyncUploads { get; private set; }
            public int CloseCalls { get; private set; }
            public int DisconnectCalls { get; private set; }

            public UploadAddressesToTemporaryStorageResponse Upload(string json)
            {
                SyncUploads++;
                return UploadCore(json);
            }

            public async Task<Tuple<UploadAddressesToTemporaryStorageResponse, string>> UploadAsync(string json)
            {
                AsyncUploads++;
                await Task.Yield();
                return Tuple.Create(UploadCore(json), string.Empty);
            }

            private UploadAddressesToTemporaryStorageResponse UploadCore(string json)
            {
                _current = JObject.Parse(json)["rows"].Select(row => (string)row["ADDRESS"]).ToArray();
                Uploads.Add(_current);
                StorageId = "fixture-" + Uploads.Count;
                return new UploadAddressesToTemporaryStorageResponse
                {
                    Status = !RejectUpload,
                    OptimizationProblemId = StorageId,
                    AddressCount = (uint)_current.Length
                };
            }

            public void Subscribe(string eventName, Action<object> handler)
            {
                Subscriptions++;
                lock (_handlers)
                {
                    if (!_handlers.TryGetValue(eventName, out var handlers))
                    {
                        handlers = new List<Action<object>>();
                        _handlers.Add(eventName, handlers);
                    }
                    handlers.Add(handler);
                }
            }

            private Action<object> Handler(string eventName)
            {
                Action<object>[] handlers;
                lock (_handlers) handlers = _handlers[eventName].ToArray();
                return value =>
                {
                    foreach (var handler in handlers) handler(value);
                };
            }

            public void Abort()
            {
                Action<object>[] errors;
                lock (_handlers)
                    errors = _handlers.TryGetValue("error", out var handlers) ? handlers.ToArray() : Array.Empty<Action<object>>();
                foreach (var error in errors)
                {
                    try
                    {
                        error("Synthetic exchange deadline");
                    }
                    catch (Exception failure)
                    {
                        if (CallbackFailure == null) CallbackFailure = failure;
                    }
                }
            }

            public void Emit(string eventName, object[] arguments)
            {
                try
                {
                    if (eventName == "disconnect")
                    {
                        Trace.Add("disconnect:" + (string)arguments[0]);
                        return;
                    }
                    var payload = (JObject)((List<object>)arguments[0])[0];
                    if ((string)payload["temporary_addresses_storage_id"] != StorageId)
                        throw new InvalidOperationException("Unexpected synthetic storage ID.");
                    if (eventName == "geocode")
                    {
                        Handler("geocode_progress")(new JObject
                        {
                            ["total"] = _current.Length,
                            ["done"] = _current.Length
                        });
                        return;
                    }
                    if (eventName != "download") throw new InvalidOperationException("Unexpected socket event.");
                    var from = (int)payload["from_index"];
                    var capacity = (int)payload["chunks_limit"] * (int)payload["chunk_size"];
                    var page = _current.Skip(from).Take(capacity).ToArray();
                    // The existing reader may request another page exactly at the end of a full batch.
                    if (page.Length == 0) return;
                    var finalPage = from + page.Length == _current.Length;
                    var response = new JArray(page.Select(address => new JObject
                    {
                        ["address"] = new JObject { ["address"] = address }
                    }));
                    void DeliverResponse()
                    {
                        if (finalPage)
                        {
                            BeforeFinalResponse?.Invoke();
                            FinalResponseDelivered = Uploads.Sum(chunk => chunk.Length) == _totalAddresses;
                        }
                        Handler("addresses_bulk")(response);
                    }
                    if (finalPage && DeferFinalResponse != null) DeferFinalResponse(DeliverResponse);
                    else DeliverResponse();
                }
                catch (Exception error)
                {
                    CallbackFailure = error;
                    // Release the SDK's existing wait instead of stranding the hosted test after a callback failure.
                    Abort();
                }
            }

            public void Disconnect() => DisconnectCalls++;

            public void Close()
            {
                CloseCalls++;
                Trace.Add("close:" + StorageId);
                lock (_handlers) _handlers.Clear();
            }
        }
    }
}