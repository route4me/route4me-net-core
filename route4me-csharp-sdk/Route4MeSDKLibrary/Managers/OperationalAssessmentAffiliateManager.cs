using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads Operational Assessment affiliates using an administrator's OA API key.</summary>
    public sealed class OperationalAssessmentAffiliateManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <summary>Creates a manager for the affiliate read operations.</summary>
        /// <param name="operationalAssessmentApiKey">OA API key sent in the x-api-key header.</param>
        public OperationalAssessmentAffiliateManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Lists affiliates, including deleted affiliates.</summary>
        /// <param name="limit">Optional limit query value; null omits it.</param>
        /// <returns>The response containing the affiliate array, when supplied.</returns>
        public OperationalAssessmentAffiliateList GetAffiliates(int? limit = null)
        {
            return GetAffiliatesAsync(limit).GetAwaiter().GetResult();
        }

        /// <summary>Lists affiliates, including deleted affiliates.</summary>
        /// <param name="limit">Optional limit query value; null omits it.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>A task whose result contains the affiliate array, when supplied.</returns>
        public Task<OperationalAssessmentAffiliateList> GetAffiliatesAsync(int? limit = null,
            CancellationToken cancellationToken = default)
        {
            var resource = "user/affiliates";
            if (limit.HasValue) resource += "?limit=" + limit.Value.ToString(CultureInfo.InvariantCulture);
            return client.ReadAsync<OperationalAssessmentAffiliateList>(resource, cancellationToken);
        }

        /// <summary>Lists active affiliates, excluding deleted affiliates.</summary>
        /// <returns>The response containing the affiliate array, when supplied.</returns>
        public OperationalAssessmentAffiliateList GetActiveAffiliates()
        {
            return GetActiveAffiliatesAsync().GetAwaiter().GetResult();
        }

        /// <summary>Lists active affiliates, excluding deleted affiliates.</summary>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>A task whose result contains the affiliate array, when supplied.</returns>
        public Task<OperationalAssessmentAffiliateList> GetActiveAffiliatesAsync(CancellationToken cancellationToken = default)
        {
            return client.ReadAsync<OperationalAssessmentAffiliateList>("user/affiliates/active", cancellationToken);
        }

        /// <summary>Reads one affiliate's information.</summary>
        /// <param name="affiliateId">Raw affiliate ID, encoded once as a path segment.</param>
        /// <returns>The response containing the affiliate object, when supplied.</returns>
        public OperationalAssessmentAffiliateResponse GetAffiliate(string affiliateId)
        {
            return GetAffiliateAsync(affiliateId).GetAwaiter().GetResult();
        }

        /// <summary>Reads one affiliate's information.</summary>
        /// <param name="affiliateId">Raw affiliate ID, encoded once as a path segment.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>A task whose result contains the affiliate object, when supplied.</returns>
        public Task<OperationalAssessmentAffiliateResponse> GetAffiliateAsync(string affiliateId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(affiliateId) || affiliateId == "." || affiliateId == "..")
                throw new ArgumentException("An affiliate ID is required.", nameof(affiliateId));

            return client.ReadAsync<OperationalAssessmentAffiliateResponse>(
                "user/affiliates/" + Uri.EscapeDataString(affiliateId), cancellationToken);
        }

        /// <summary>Releases this manager's HTTP client and handler.</summary>
        public void Dispose()
        {
            client.Dispose();
        }
    }
}