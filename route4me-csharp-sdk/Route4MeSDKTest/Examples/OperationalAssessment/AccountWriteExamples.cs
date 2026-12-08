using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    /// <summary>Invoke an example explicitly with the intended account and user identifiers.</summary>
    public static class AccountWriteExamples
    {
        public static Task<JObject> LoginAsync(OperationalAssessmentAccountManager manager, string email,
            string password, CancellationToken cancellationToken = default)
            => manager.LoginUserAsync(email, password, cancellationToken);

        public static Task<JToken> EndSessionAsync(OperationalAssessmentAccountManager manager, string sessionCookie,
            CancellationToken cancellationToken = default)
            => manager.LogoutUserAsync(sessionCookie, cancellationToken);

        public static Task<JObject> RegisterAsync(OperationalAssessmentAccountManager manager,
            JObject participantFields, CancellationToken cancellationToken = default)
            => manager.RegisterParticipantAsync(participantFields, cancellationToken);

        public static Task<JObject> ChangeAdminLocaleAsync(OperationalAssessmentAccountManager manager,
            string adminId, string locale, CancellationToken cancellationToken = default)
            => manager.UpdateAdminAsync(adminId, new JObject { ["locale"] = locale }, cancellationToken);

        public static Task<JObject> ChangeAffiliateStatusAsync(OperationalAssessmentAccountManager manager,
            string affiliateId, bool active, CancellationToken cancellationToken = default)
            => manager.UpdateAffiliateAsync(affiliateId, new JObject { ["is_active"] = active }, cancellationToken);

        public static Task<JObject> UpdateParticipantAsync(OperationalAssessmentAccountManager manager,
            string participantId, JObject participantFields, CancellationToken cancellationToken = default)
            => manager.UpdateParticipantAsync(participantId, participantFields, cancellationToken);

        public static Task<byte[]> ChangeGeofenceAsync(AccountGeofenceSettingsManager manager,
            string type, string size, string timeOnSite, CancellationToken cancellationToken = default)
            => manager.UpdateGeofenceSettingsAsync(type, size, timeOnSite, cancellationToken);
    }
}
