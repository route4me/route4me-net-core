using System;
using System.IO;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    public static class ApiKeyListExample
    {
        /// <summary>Writes the number of records on the first page. Key values stay out of the output.</summary>
        public static void PrintCount(string sessionToken, TextWriter output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            using (var manager = new OperationalAssessmentApiKeyManager(sessionToken))
            {
                var page = manager.GetApiKeys(offset: 0, limit: 50);
                output.WriteLine(page.Data.Length);
            }
        }
    }
}
