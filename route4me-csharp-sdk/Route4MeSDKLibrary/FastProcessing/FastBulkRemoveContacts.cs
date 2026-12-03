using System;
using System.Threading;
using System.Threading.Tasks;

namespace Route4MeSDK.FastProcessing
{
    public class FastBulkRemoveContacts
    {
        private sealed class RemovalProgress
        {
            public int Count;
        }

        // Expose live progress for the latest invocation without sharing totals between calls.
        private volatile RemovalProgress _progress = new RemovalProgress();

        public FastBulkRemoveContacts(string ApiKey)
        {
            if (ApiKey != "") apiKey = ApiKey;
        }

        public int TotalRemovedContacts
        {
            get => Volatile.Read(ref _progress.Count);
            set => Volatile.Write(ref _progress.Count, value);
        }

        public int ChunkPause { get; set; } = 2000;

        public int RemoveContactsChunkSize { get; set; } = 300;

        public string apiKey { get; set; }

        public bool PrintMessagesOnConsole { get; set; } = false;

        public int RemoveAddressBookContacts(long[] contactIDs, out string errorString)
        {
            errorString = "";
            var progress = new RemovalProgress();
            _progress = progress;

            var chunkSize = RemoveContactsChunkSize;
            if (chunkSize <= 0) throw new ArgumentOutOfRangeException(nameof(RemoveContactsChunkSize));

            var chunkCount = Math.DivRem(contactIDs.Length, chunkSize, out var remainder);
            if (remainder > 0) chunkCount++;

            var chunks = new long[chunkCount][];
            for (var index = 0; index < chunkCount; index++)
            {
                var offset = index * chunkSize;
                var chunk = new long[Math.Min(chunkSize, contactIDs.Length - offset)];
                Array.Copy(contactIDs, offset, chunk, 0, chunk.Length);
                chunks[index] = chunk;
            }

            var key = apiKey;
            Parallel.ForEach(chunks, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
                chunk =>
                {
                    var manager = new Route4MeManagerV5(key);
                    if (manager.RemoveAddressBookContacts(chunk, out _))
                    {
                        var total = Interlocked.Add(ref progress.Count, chunk.Length);
                        if (PrintMessagesOnConsole)
                            Console.WriteLine($"The chunk of the {chunk.Length} contacts removed --- {total - chunk.Length}");
                    }
                    else if (PrintMessagesOnConsole)
                    {
                        Console.WriteLine($"Cannot remove the chunk of the contacts: {Environment.NewLine}" +
                            string.Join(",", chunk));
                    }
                });

            return progress.Count;
        }
    }
}