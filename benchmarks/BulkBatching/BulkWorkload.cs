using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDK;

using Route4MeSDK.FastProcessing;

namespace Route4Me.BulkBatchingBenchmarks
{
    internal sealed class BulkWorkload
    {
        private readonly BatchTransport _transport;
        private readonly FastBulkRemoveContacts _remover;
        private readonly long[] _ids;
        private readonly int _size;
        private readonly ResponsePattern _pattern;
        private readonly long[][] _preparedChunks;

        internal BulkWorkload(BatchTransport transport, int count, int size, bool duplicates, ResponsePattern pattern)
        {
            _transport = transport;
            _ids = BatchInputs.Create(count, duplicates);
            _size = size;
            _pattern = pattern;
            _preparedChunks = BatchInputs.ArrayCopies(_ids, size);
            _remover = new FastBulkRemoveContacts("") { RemoveContactsChunkSize = size };
        }

        internal int Run(bool materializeOnce, bool verify)
        {
            var oneShot = materializeOnce ? new OneShotIds(_ids) : null;
            var input = oneShot == null ? _ids : oneShot.ToArray();
            using (var operation = new BatchOperation(_ids, _size, _pattern, verify))
            {
                _transport.Register(1, operation);
                try
                {
                    var total = _remover.RemoveAddressBookContacts(input, out var error);
                    if (verify)
                    {
                        _transport.VerifyNoUnexpectedRequests();
                        operation.Verify(total, error);
                        BatchInputs.Require(_remover.TotalRemovedContacts == total, "Latest-operation progress changed.");
                        BatchInputs.Require(input.SequenceEqual(_ids), "The public method changed the caller's input.");
                        if (oneShot != null) BatchInputs.Require(oneShot.Enumerations == 1, "Input adaptation did not enumerate once.");
                    }
                    return total;
                }
                finally
                {
                    _transport.Unregister(1);
                }
            }
        }

        internal int DispatchPrepared(bool verify)
        {
            using (var operation = new BatchOperation(_ids, _size, _pattern, verify))
            {
                _transport.Register(1, operation);
                try
                {
                    var total = 0;
                    Parallel.ForEach(_preparedChunks, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, chunk =>
                    {
                        var manager = new Route4MeManagerV5("");
                        if (manager.RemoveAddressBookContacts(chunk, out _)) Interlocked.Add(ref total, chunk.Length);
                    });
                    if (verify)
                    {
                        _transport.VerifyNoUnexpectedRequests();
                        operation.Verify(total, "");
                    }
                    return total;
                }
                finally { _transport.Unregister(1); }
            }
        }
    }
}
