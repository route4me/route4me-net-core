using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

using Microsoft.Extensions.Logging;

namespace Route4MeSDKLibrary
{
    /// <summary>
    ///     Manages <see cref="System.Net.Http.HttpClient" /> in order to enable re-usage of
    ///     <see cref="System.Net.Http.HttpClient" />. Also support GC logic for those instances which are not in use for some
    ///     period of time.
    /// </summary>
    internal class HttpClientHolderManager
    {
        private static readonly Dictionary<string, HttpClientWrapper> HttpClientWrappers =
            new Dictionary<string, HttpClientWrapper>();

        private static readonly object SyncRoot = new object();

        /// <summary>
        ///     Gets or sets the HTTP request timeout. Default is 30 seconds.
        ///     Change this value to configure the timeout for all HTTP requests made by the SDK.
        /// </summary>
        public static TimeSpan RequestsTimeout { get; set; } = TimeSpan.FromSeconds(30);

        static HttpClientHolderManager()
        {
            // ReSharper disable once ObjectCreationAsStatement
            new SequentialTimer(OnTimerCallback, TimeSpan.FromHours(2));
        }

        public static HttpClientHolder AcquireHttpClientHolder(string baseAddress, string apiKey = null, ILogger logger = null)
        {
            lock (SyncRoot)
            {
                HttpClientWrapper wrapper;
                if (HttpClientWrappers.TryGetValue(baseAddress, out var prev))
                {
                    prev.RefCount++;
                    prev.LastAccess = DateTime.Now;
                    wrapper = prev;
                }
                else
                {
                    wrapper = new HttpClientWrapper(CreateHttpClient(baseAddress, apiKey));
                    HttpClientWrappers.Add(baseAddress, wrapper);
                }

                return new HttpClientHolder(wrapper.HttpClient, baseAddress, logger);
            }
        }

        public static void ReleaseHttpClientHolder(string baseAddress)
        {
            lock (SyncRoot)
            {
                if (HttpClientWrappers.TryGetValue(baseAddress, out var wrapper))
                {
                    if (wrapper.RefCount > 0) wrapper.RefCount--;
                    wrapper.LastAccess = DateTime.Now;
                }
            }
        }

        internal static HttpClient CreateNoRedirectClient()
        {
            return CreateNoRedirectClient(false, null);
        }

        internal static HttpClient CreateNoRedirectClient(bool disableCookies, HttpMessageHandler handler)
        {
            handler = handler ?? Route4MeConfig.HttpMessageHandlerFactory?.Invoke() ?? new HttpClientHandler();
            try
            {
                var transport = handler;
                while (transport is DelegatingHandler delegatingHandler)
                    transport = delegatingHandler.InnerHandler;

                // Also supports SocketsHttpHandler on runtimes where it is available.
                transport?.GetType().GetProperty("AllowAutoRedirect")?.SetValue(transport, false);
                if (disableCookies) transport?.GetType().GetProperty("UseCookies")?.SetValue(transport, false);
                return new HttpClient(handler) { Timeout = Route4MeConfig.HttpTimeout };
            }
            catch
            {
                handler.Dispose();
                throw;
            }
        }

        private static HttpClient CreateHttpClient(string baseAddress, string apiKey = null)
        {
            HttpClient result = Route4MeConfig.HttpMessageHandlerFactory != null
                ? new HttpClient(Route4MeConfig.HttpMessageHandlerFactory())
                {
                    BaseAddress = new Uri(baseAddress),
                    Timeout = RequestsTimeout
                }
                : new HttpClient { BaseAddress = new Uri(baseAddress), Timeout = RequestsTimeout };

            result.DefaultRequestHeaders.Accept.Clear();
            result.DefaultRequestHeaders.ConnectionClose = false;
            result.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (apiKey != null)
            {
                result.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }

            ServicePointManager.FindServicePoint(new Uri(baseAddress)).ConnectionLeaseTimeout = 60 * 1000;

            return result;
        }

        private static void OnTimerCallback()
        {
            lock (SyncRoot)
            {
                var now = DateTime.Now;
                var keysToRemove = new List<string>();
                foreach (var kvp in HttpClientWrappers)
                    if (kvp.Value.RefCount == 0 && now - kvp.Value.LastAccess > TimeSpan.FromHours(1))
                        keysToRemove.Add(kvp.Key);

                foreach (var key in keysToRemove)
                {
                    if (HttpClientWrappers.TryGetValue(key, out var removed))
                    {
                        HttpClientWrappers.Remove(key);
                        removed.HttpClient.Dispose();
                    }
                }
            }
        }

        private class HttpClientWrapper
        {
            public HttpClientWrapper(HttpClient httpClient)
            {
                HttpClient = httpClient;
                LastAccess = DateTime.Now;
                RefCount = 1;
            }

            public DateTime LastAccess { get; set; }
            public HttpClient HttpClient { get; }
            public int RefCount { get; set; }
        }
    }
}
