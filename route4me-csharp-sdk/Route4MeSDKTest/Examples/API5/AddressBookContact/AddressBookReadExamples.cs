using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.AddressBookContact;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Read-only address book examples using ROUTE4ME_API_KEY without printing contact data.
    /// </summary>
    public static class AddressBookReadExamples
    {
        /// <summary>Reads one page; it does not fetch subsequent pages automatically.</summary>
        /// <param name="page">Positive page number.</param>
        /// <param name="perPage">Positive number of requested records.</param>
        /// <param name="display">Exactly all, routed, or unrouted.</param>
        /// <param name="query">Optional search text, passed unchanged.</param>
        /// <param name="error">The SDK error result, if any.</param>
        /// <returns>The unchanged typed SDK response, which can contain contact data.</returns>
        public static AddressBookContactsResponse ReadPage(uint page, uint perPage, string display, string query, out ResultResponse error)
        {
            var parameters = PageParameters(page, perPage, display, query);
            return new AddressBookContactsManagerV5(ApiKey()).GetAddressBookContactsPaginated(parameters, out error);
        }

        /// <summary>Reads one page asynchronously without printing contact data.</summary>
        /// <param name="page">Positive page number.</param>
        /// <param name="perPage">Positive number of requested records.</param>
        /// <param name="display">Exactly all, routed, or unrouted.</param>
        /// <param name="query">Optional search text, passed unchanged.</param>
        /// <returns>The unchanged response and error pair from the SDK.</returns>
        public static Task<Tuple<AddressBookContactsResponse, ResultResponse>> ReadPageAsync(uint page, uint perPage, string display, string query)
        {
            var parameters = PageParameters(page, perPage, display, query);
            return new AddressBookContactsManagerV5(ApiKey()).GetAddressBookContactsPaginatedAsync(parameters);
        }

        /// <summary>Reads address clusters without printing coordinates or contact data.</summary>
        /// <param name="display">Exactly all, routed, or unrouted.</param>
        /// <param name="query">Optional search text, passed unchanged.</param>
        /// <param name="error">The SDK error result, if any.</param>
        /// <returns>The unchanged typed cluster response.</returns>
        public static AddressBookContactsClusteringResponse ReadClusters(string display, string query, out ResultResponse error)
        {
            var parameters = ClusterParameters(display, query);
            return new AddressBookContactsManagerV5(ApiKey()).GetAddressBookContactsClustering(parameters, out error);
        }

        /// <summary>Reads address clusters asynchronously without printing their contents.</summary>
        /// <param name="display">Exactly all, routed, or unrouted.</param>
        /// <param name="query">Optional search text, passed unchanged.</param>
        /// <returns>The unchanged response and error pair from the SDK.</returns>
        public static Task<Tuple<AddressBookContactsClusteringResponse, ResultResponse>> ReadClustersAsync(string display, string query)
        {
            var parameters = ClusterParameters(display, query);
            return new AddressBookContactsManagerV5(ApiKey()).GetAddressBookContactsClusteringAsync(parameters);
        }

        /// <summary>Reads custom-field metadata without printing labels or values.</summary>
        /// <param name="error">The SDK error result, if any.</param>
        /// <returns>The unchanged typed custom-field response.</returns>
        public static CustomFieldsResponse ReadCustomFields(out ResultResponse error)
        {
            return new AddressBookContactsManagerV5(ApiKey()).GetCustomFields(out error);
        }

        /// <summary>Reads custom-field metadata asynchronously without printing labels or values.</summary>
        /// <returns>The unchanged response and error pair from the SDK.</returns>
        public static Task<Tuple<CustomFieldsResponse, ResultResponse>> ReadCustomFieldsAsync()
        {
            return new AddressBookContactsManagerV5(ApiKey()).GetCustomFieldsAsync();
        }

        private static AddressBookParametersPaginated PageParameters(uint page, uint perPage, string display, string query)
        {
            if (page == 0) throw new ArgumentOutOfRangeException(nameof(page), "Supply a positive page number.");
            if (perPage == 0) throw new ArgumentOutOfRangeException(nameof(perPage), "Supply a positive page size.");
            RequireDisplay(display);
            return new AddressBookParametersPaginated
            {
                Page = page,
                PerPage = perPage,
                Display = display,
                Query = query
            };
        }

        private static AddressBookParametersClustering ClusterParameters(string display, string query)
        {
            RequireDisplay(display);
            return new AddressBookParametersClustering
            {
                Display = display,
                Query = query
            };
        }

        private static void RequireDisplay(string display)
        {
            if (display != "all" && display != "routed" && display != "unrouted")
                throw new ArgumentException("Supply all, routed, or unrouted.", nameof(display));
        }

        private static string ApiKey()
        {
            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Set ROUTE4ME_API_KEY before reading the address book.");
            return apiKey;
        }
    }
}