using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.TrackingHistory;

namespace Route4MeSDK.Examples
{
    public static class TrackingHistoryExportExample
    {
        public static async Task<int> RunAsync(string[] args)
        {
            const string usage = "tracking-history-export <member-id> <csv|json|xml> <start-unix-seconds> <end-unix-seconds> <new-output-file> [--async]\nSet ROUTE4ME_API_KEY in the environment. Exports one member's custom time range.\nTimes are nonnegative Unix seconds, with start no later than end.\nThe output file must not exist. Prints only the number of saved bytes.";
            if (args != null && args.Length == 2 && args[0] == "tracking-history-export" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }
            if (args == null || (args.Length != 6 && args.Length != 7) || args[0] != "tracking-history-export" ||
                !long.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var memberId) ||
                (args[2] != "csv" && args[2] != "json" && args[2] != "xml") ||
                !long.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out var start) ||
                !long.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out var end) || start > end ||
                string.IsNullOrWhiteSpace(args[5]) || args[5].StartsWith("--", StringComparison.Ordinal) ||
                (args.Length == 7 && args[6] != "--async"))
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            string outputPath;
            try
            {
                outputPath = Path.GetFullPath(args[5]);
                if (File.Exists(outputPath) || Directory.Exists(outputPath) || !Directory.Exists(Path.GetDirectoryName(outputPath)))
                    throw new IOException();
            }
            catch (Exception)
            {
                Console.Error.WriteLine("Choose a new output file in an existing directory.");
                return 2;
            }

            var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before exporting tracking history.");
                return 2;
            }

            try
            {
                var manager = new TrackingHistoryManagerV5(key);
                var query = new TrackingHistoryExportQuery
                {
                    MemberId = memberId,
                    Format = args[2],
                    TimePeriod = "custom",
                    StartDate = start,
                    EndDate = end,
                    Download = true
                };
                byte[] content;
                ResultResponse error;
                if (args.Length == 7)
                {
                    var result = await manager.ExportTrackingHistoryAsync(query).ConfigureAwait(false);
                    content = result.Item1;
                    error = result.Item2;
                }
                else content = manager.ExportTrackingHistory(query, out error);

                if (error != null || content == null) return Failed();
                using (var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(content, 0, content.Length);
                Console.WriteLine($"Saved {content.Length} bytes.");
                return 0;
            }
            catch (Exception)
            {
                return Failed();
            }
        }

        private static int Failed()
        {
            Console.Error.WriteLine("The tracking history could not be exported to the new file.");
            return 1;
        }
    }
}