using System;
using System.IO;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using Route4MeSDK.FastProcessing;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class FastFileReadingPathTests
    {
        [Test]
        public void ReadsSingleCharacterFilenameFromApplicationDirectory()
        {
            var fileName = "abcdefghijklmnopqrstuvwxyz0123456789".Select(character => character.ToString())
                .First(candidate => !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, candidate)) &&
                    !Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, candidate)));
            var filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
            var otherDirectory = Path.Combine(Path.GetTempPath(), "route4me-file-path-" + Guid.NewGuid().ToString("N"));
            var previousDirectory = Environment.CurrentDirectory;
            CreateReadableFile(filePath);
            try
            {
                Directory.CreateDirectory(otherDirectory);
                Environment.CurrentDirectory = otherDirectory;
                Assert.That(ReadAndCaptureDiagnostic(fileName), Is.Empty);
            }
            finally
            {
                Environment.CurrentDirectory = previousDirectory;
                File.Delete(filePath);
                if (Directory.Exists(otherDirectory)) Directory.Delete(otherDirectory);
            }
        }

        [Test]
        public void ReadsNativeAbsoluteFilename()
        {
            var filePath = Path.Combine(Path.GetTempPath(), "route4me-file-path-" + Guid.NewGuid().ToString("N") + ".json");
            CreateReadableFile(filePath);
            try
            {
                Assert.That(ReadAndCaptureDiagnostic(filePath), Is.Empty);
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        [Test]
        public void PreservesNativeRootedPathsWithoutOpeningThem()
        {
            var resolver = typeof(FastFileReading).GetMethod("ResolveFilePath", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(resolver, Is.Not.Null);
            var rootedPaths = Path.DirectorySeparatorChar == '\\'
                ? new[] { @"\\unreachable.invalid\share\input.json", @"\temp\input.json" }
                : new[] { "/tmp/input.json", "//unreachable.invalid/share/input.json" };

            foreach (var path in rootedPaths)
                Assert.That(resolver.Invoke(null, new object[] { path }), Is.EqualTo(path));
        }

        [TestCase(null)]
        [TestCase("")]
        public void InvalidFilenameUsesExistingErrorDiagnostic(string fileName)
        {
            Assert.That(ReadAndCaptureDiagnostic(fileName), Does.StartWith("Error during JSON file readinf. "));
        }

        [Test]
        public void MissingFileUsesExistingErrorDiagnostic()
        {
            var fileName = "route4me-missing-" + Guid.NewGuid().ToString("N") + ".json";
            Assert.That(ReadAndCaptureDiagnostic(fileName), Does.StartWith("Error during JSON file readinf. "));
        }

        private static void CreateReadableFile(string path)
        {
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                // The reader currently creates a 1,204-byte view; keep these path tests
                // independent of its separate behavior for files shorter than that view.
                file.SetLength(2048);
            }
        }

        private static string ReadAndCaptureDiagnostic(string fileName)
        {
            var previousOutput = Console.Out;
            using (var output = new StringWriter())
            {
                try
                {
                    Console.SetOut(output);
                    new FastFileReading().fastReadFromFile(fileName);
                    return output.ToString();
                }
                finally
                {
                    Console.SetOut(previousOutput);
                }
            }
        }
    }
}