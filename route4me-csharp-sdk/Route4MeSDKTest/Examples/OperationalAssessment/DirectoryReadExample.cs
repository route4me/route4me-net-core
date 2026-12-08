using System;
using System.IO;

using Newtonsoft.Json.Linq;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    /// <summary>Reads OA directory counts and availability without printing personal information.</summary>
    public static class DirectoryReadExample
    {
        public static void PrintCounts(string apiKey, string adminId, string vendorId, string participantId, TextWriter output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            using (var manager = new OperationalAssessmentDirectoryManager(apiKey))
            {
                output.WriteLine("Admins returned: " + ((JArray)manager.GetAdmins()["data"]).Count);
                output.WriteLine("Active admins returned: " + ((JArray)manager.GetActiveAdmins()["data"]).Count);
                output.WriteLine("Vendors returned: " + ((JArray)manager.GetVendors()["data"]).Count);
                output.WriteLine("Active vendors returned: " + ((JArray)manager.GetActiveVendors()["data"]).Count);
                output.WriteLine("Inactive participants returned: " + ((JArray)manager.GetInactiveParticipants()["data"]).Count);
                output.WriteLine("Participants on first page: " + ((JArray)manager.GetPlainParticipants(0, 10)["data"]).Count);
                manager.GetAdmin(adminId);
                manager.GetVendor(vendorId);
                manager.GetParticipant(participantId);
                output.WriteLine("Admin, vendor and participant records retrieved.");
            }
        }
    }
}
