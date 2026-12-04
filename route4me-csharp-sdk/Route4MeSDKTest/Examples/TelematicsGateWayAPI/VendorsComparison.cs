using System;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDK.Examples
{
    public sealed partial class Route4MeExamples
    {
        /// <summary>
        /// The example refers to the process of comparing selected vendors. 
        /// </summary>
        public void VendorsComparison()
        {
            // Create the manager with the api key
            var route4Me = new Route4MeManager(ActualApiKey);

            var vendorParameters = new TelematicsVendorParameters()
            {
                Vendors = "55,56,57"
            };

            // Run the query
            var vendors = route4Me.SearchTelematicsVendors(vendorParameters,
                out string errorString);

            // Do not print transport diagnostics: they can contain request credentials.
            if (!string.IsNullOrEmpty(errorString))
            {
                Console.WriteLine("Unable to compare vendors.");
                return;
            }

            if (vendors?.Vendors == null)
            {
                Console.WriteLine("Vendor data unavailable.");
                return;
            }

            if (vendors.Vendors.Length == 0) Console.WriteLine("No vendors returned.");
            foreach (var vendor in vendors.Vendors)
            {
                if (vendor == null)
                {
                    Console.WriteLine("Vendor data unavailable.");
                    continue;
                }

                Console.WriteLine("Vendor: " + (vendor.Name ?? vendor.ID ?? "unnamed"));
                if (vendor.Features == null)
                {
                    Console.WriteLine("  Feature data unavailable.");
                    continue;
                }

                if (vendor.Features.Length == 0) Console.WriteLine("  No features returned.");
                foreach (var feature in vendor.Features)
                {
                    if (feature == null)
                    {
                        Console.WriteLine("  Feature data unavailable.");
                        continue;
                    }

                    var group = string.IsNullOrEmpty(feature.FeatureGroup) ? "" : " (" + feature.FeatureGroup + ")";
                    Console.WriteLine("  " + (feature.Name ?? feature.Slug ?? feature.ID ?? "Unnamed feature") + group);
                }
            }
        }
    }
}