using System;
using System.IO;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    /// <summary>Explicitly invoked affiliate reads with count-only output.</summary>
    public static class AffiliateReadExample
    {
        /// <summary>Reads an affiliate, the affiliate list and the active list without printing account data.</summary>
        /// <param name="operationalAssessmentApiKey">An administrator's OA API key.</param>
        /// <param name="affiliateId">An existing raw affiliate ID.</param>
        /// <param name="output">Destination for counts and availability only.</param>
        /// <param name="limit">Optional limit for the all-affiliates request.</param>
        public static void PrintCounts(string operationalAssessmentApiKey, string affiliateId, TextWriter output, int? limit = null)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            using (var manager = new OperationalAssessmentAffiliateManager(operationalAssessmentApiKey))
            {
                var detail = manager.GetAffiliate(affiliateId);
                var all = manager.GetAffiliates(limit);
                var active = manager.GetActiveAffiliates();
                output.WriteLine("Affiliates returned: " + (all.Data == null ? "unavailable" : all.Data.Length.ToString()));
                output.WriteLine("Active affiliates returned: " + (active.Data == null ? "unavailable" : active.Data.Length.ToString()));
                output.WriteLine(detail.Data == null ? "Affiliate detail: unavailable" : "Affiliate detail: available");
            }
        }
    }
}