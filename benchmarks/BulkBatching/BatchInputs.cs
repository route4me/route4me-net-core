using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Route4Me.BulkBatchingBenchmarks
{
    internal static class BatchInputs
    {
        internal const long DomainWidth = 1000000;

        internal static long[] Create(int count, bool duplicates, long domain = 1)
        {
            return Enumerable.Range(0, count).Select(index => domain * DomainWidth + (duplicates ? index / 3 : index)).ToArray();
        }

        // Isolated model of #266 preprocessing, not a replacement SDK implementation.
        internal static long[][] ArrayCopies(long[] ids, int size)
        {
            var count = Math.DivRem(ids.Length, size, out var remainder) + (remainder == 0 ? 0 : 1);
            var chunks = new long[count][];
            for (var index = 0; index < count; index++)
            {
                var offset = index * size;
                var chunk = new long[Math.Min(size, ids.Length - offset)];
                Array.Copy(ids, offset, chunk, 0, chunk.Length);
                chunks[index] = chunk;
            }
            return chunks;
        }

        // Unmeasured comparison confined to this consumer project. Every emitted array is independently owned.
        internal static long[][] SinglePass(IEnumerable<long> ids, int size)
        {
            var chunks = new List<long[]>();
            var current = new List<long>(size);
            foreach (var id in ids)
            {
                current.Add(id);
                if (current.Count != size) continue;
                chunks.Add(current.ToArray());
                current.Clear();
            }
            if (current.Count != 0) chunks.Add(current.ToArray());
            return chunks.ToArray();
        }

        internal static void VerifyChunks(long[] input, int size, long[][] chunks)
        {
            Require(chunks.Length == (input.Length + size - 1) / size, "Partition count changed.");
            Require(chunks.SelectMany(chunk => chunk).SequenceEqual(input), "Partition order or duplicate membership changed.");
            for (var index = 0; index < chunks.Length; index++)
            {
                Require(chunks[index].Length == Math.Min(size, input.Length - index * size), "Partition boundary changed.");
                Require(!ReferenceEquals(chunks[index], input), "Partition aliases the caller's array.");
                for (var earlier = 0; earlier < index; earlier++)
                    Require(!ReferenceEquals(chunks[index], chunks[earlier]), "A mutable chunk buffer was reused.");
            }
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }

    internal sealed class OneShotIds : IEnumerable<long>
    {
        private readonly long[] _ids;
        private int _enumerations;
        internal OneShotIds(long[] ids) { _ids = ids; }
        internal int Enumerations => _enumerations;
        public IEnumerator<long> GetEnumerator()
        {
            if (Interlocked.Increment(ref _enumerations) != 1) throw new InvalidOperationException("One-shot IDs were enumerated twice.");
            return ((IEnumerable<long>)_ids).GetEnumerator();
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
