using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDK;

namespace Route4MeSDKTest.Examples.Telematics
{
    /// <summary>Registers the specified member and reports whether the service returned a registration token.</summary>
    public static class RegisterTelematicsMemberExample
    {
        /// <summary>Issues one registration request and writes its outcome to the supplied writer.</summary>
        public static async Task<bool> RunAsync(string apiKey, long memberId, TextWriter output,
            CancellationToken cancellationToken = default)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            var manager = new Route4MeManager(apiKey);
            var result = await manager.RegisterTelematicsMemberByIdAsync(memberId, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrEmpty(result.Item2))
            {
                output.WriteLine("Registration request failed.");
                return false;
            }

            var hasToken = !string.IsNullOrEmpty(result.Item1?.ApiToken);
            output.WriteLine(hasToken ? "Registration token received." : "No registration token returned.");
            return hasToken;
        }
    }
}
