using System;
using System.Threading;
using System.Threading.Tasks;

namespace Route4MeSDKLibrary
{
    internal static class SyncHttpOperation
    {
        public static Task<T> Start<T>(Func<Task<T>> operation)
        {
            if (SynchronizationContext.Current == null && TaskScheduler.Current == TaskScheduler.Default)
                return operation();

            // Wait on the receipt so the blocked caller cannot inline the queued operation.
            // Return the original task and keep exceptions thrown before it was returned synchronous.
            var started = new TaskCompletionSource<Task<T>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = Task.Run(() =>
            {
                try
                {
                    started.SetResult(operation());
                }
                catch (Exception error)
                {
                    started.SetException(error);
                }
            });
            return started.Task.GetAwaiter().GetResult();
        }
    }
}