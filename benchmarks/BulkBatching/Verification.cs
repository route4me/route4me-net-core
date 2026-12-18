using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDK.FastProcessing;

namespace Route4Me.BulkBatchingBenchmarks
{
    internal static class Verification
    {
        internal static async Task Run()
        {
            var partitions = 0;
            var operations = 0;
            var dispatches = 0;
            using (var transport = new BatchTransport())
            {
                foreach (var count in new[] { 0, 1, 2, 3, 6, 7, 300, 301, 601 })
                foreach (var size in new[] { 2, 300 })
                foreach (var duplicates in new[] { false, true })
                {
                    var input = BatchInputs.Create(count, duplicates);
                    BatchInputs.VerifyChunks(input, size, BatchInputs.ArrayCopies(input, size));
                    BatchInputs.VerifyChunks(input, size, BatchInputs.SinglePass(input, size));
                    var oneShot = new OneShotIds(input);
                    BatchInputs.VerifyChunks(input, size, BatchInputs.SinglePass(oneShot, size));
                    BatchInputs.Require(oneShot.Enumerations == 1, "The single-pass model repeated enumeration.");
                    partitions += 3;
                    foreach (var pattern in new[] { ResponsePattern.Accepted, ResponsePattern.Mixed })
                    {
                        var workload = new BulkWorkload(transport, count, size, duplicates, pattern);
                        workload.DispatchPrepared(verify: true);
                        dispatches++;
                        foreach (var materialize in new[] { false, true })
                        for (var repeat = 0; repeat < 2; repeat++)
                        {
                            workload.Run(materialize, verify: true);
                            operations++;
                        }
                    }
                }
                foreach (var pattern in new[] { ResponsePattern.Rejected, ResponsePattern.FalseBody, ResponsePattern.TransportFailure })
                foreach (var materialize in new[] { false, true })
                {
                    new BulkWorkload(transport, 7, 2, true, pattern).Run(materialize, verify: true);
                    operations++;
                }
                foreach (var sameInstance in new[] { false, true })
                {
                    await VerifyOverlap(transport, sameInstance);
                    operations += 2;
                }
                VerifyRepeatTransition(transport);
                operations += 3;
                transport.VerifyNoUnexpectedRequests();
            }
            BatchInputs.Require(partitions == 108 && operations == 301 && dispatches == 72, "Verification coverage count changed.");
            Console.WriteLine("Verified 108 partition outputs, 301 public bulk operations and 72 prepartitioned dispatch controls.");
        }

        private static void VerifyRepeatTransition(BatchTransport transport)
        {
            var remover = new FastBulkRemoveContacts("") { RemoveContactsChunkSize = 2 };
            foreach (var count in new[] { 3, 0, 1 })
            {
                using (var operation = new BatchOperation(BatchInputs.Create(count, false, 61), 2, ResponsePattern.Accepted, true))
                {
                    transport.Register(61, operation);
                    try
                    {
                        var total = remover.RemoveAddressBookContacts(operation.Input, out var error);
                        operation.Verify(total, error);
                        BatchInputs.Require(remover.TotalRemovedContacts == count, "Repeated/empty calls kept stale progress.");
                    }
                    finally { transport.Unregister(61); }
                }
            }
        }

        private static async Task VerifyOverlap(BatchTransport transport, bool sameInstance)
        {
            var firstRemover = new FastBulkRemoveContacts("") { RemoveContactsChunkSize = 2 };
            var secondRemover = sameInstance ? firstRemover : new FastBulkRemoveContacts("") { RemoveContactsChunkSize = 2 };
            using (var firstOperation = new BatchOperation(BatchInputs.Create(4, true, 71), 2, ResponsePattern.Accepted, true))
            using (var secondOperation = new BatchOperation(BatchInputs.Create(3, true, 72), 2, ResponsePattern.Mixed, true))
            using (var entered = new ManualResetEventSlim())
            {
                var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                firstOperation.BeforeResponse = async () =>
                {
                    entered.Set();
                    await release.Task.WaitAsync(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
                };
                transport.Register(71, firstOperation);
                transport.Register(72, secondOperation);
                var first = Task.Factory.StartNew(() =>
                {
                    var total = firstRemover.RemoveAddressBookContacts(firstOperation.Input, out var error);
                    return Tuple.Create(total, error);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                try
                {
                    try
                    {
                        BatchInputs.Require(entered.Wait(TimeSpan.FromSeconds(15)), "First overlapping call did not reach the handler.");
                        var secondTotal = secondRemover.RemoveAddressBookContacts(secondOperation.Input, out var secondError);
                        secondOperation.Verify(secondTotal, secondError);
                        BatchInputs.Require(secondRemover.TotalRemovedContacts == secondTotal, "Latest call's live progress changed.");
                    }
                    finally
                    {
                        release.TrySetResult(true);
                        await first.WaitAsync(TimeSpan.FromSeconds(25));
                    }
                    firstOperation.Verify(first.Result.Item1, first.Result.Item2);
                    BatchInputs.Require(secondRemover.TotalRemovedContacts == secondOperation.ExpectedTotal, "An earlier call overwrote the latest total.");
                    if (!sameInstance) BatchInputs.Require(firstRemover.TotalRemovedContacts == firstOperation.ExpectedTotal, "Instances shared progress.");
                    // Both sets of retained captured payloads are checked after every caller finishes.
                    secondOperation.Verify(secondOperation.ExpectedTotal, "");
                    transport.VerifyNoUnexpectedRequests();
                }
                finally
                {
                    transport.Unregister(71);
                    transport.Unregister(72);
                }
            }
        }
    }
}
