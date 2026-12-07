using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using CsvHelper;

using NUnit.Framework;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.FastProcessing;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class BulkGeocodingCsvTests
    {
        private string _path;
        private FastBulkGeocoding _geocoding;
        private ConcurrentBag<string[]> _submitted;
        private Dictionary<string, string> _originalMapping;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), $"bulk-geocoding-{Guid.NewGuid():N}.csv");
            _submitted = new ConcurrentBag<string[]>();
            _originalMapping = FastFileReading.csvAddressMapping;
            FastFileReading.csvAddressMapping = new Dictionary<string, string> { ["address"] = nameof(AddressBookContact.Address1) };

            Action<List<AddressBookContact>> submit = contacts =>
                _submitted.Add(contacts.Select(contact => contact.Address1).ToArray());
            var constructor = typeof(FastBulkGeocoding).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(string), typeof(Action<List<AddressBookContact>>) }, null);
            Assert.That(constructor, Is.Not.Null);
            _geocoding = (FastBulkGeocoding)constructor.Invoke(new object[] { "unused", submit });
            _geocoding.CsvChunkSize = 2;
        }

        [TearDown]
        public void TearDown()
        {
            FastFileReading.csvAddressMapping = _originalMapping;
            File.Delete(_path);
        }

        [Test]
        public void MissingFileReturnsItsPathBeforeSubmitting()
        {
            _geocoding.UploadLargeContactsCsvFile(_path, out var error);

            Assert.That(error, Is.EqualTo($"The file {_path} doesn't exist."));
            Assert.That(_submitted, Is.Empty);
        }

        [Test]
        public void EmptyFileRaisesHeaderErrorBeforeSubmitting()
        {
            File.WriteAllBytes(_path, Array.Empty<byte>());

            Assert.Throws<CsvReaderException>(() => _geocoding.UploadLargeContactsCsvFile(_path, out _));
            Assert.That(_submitted, Is.Empty);
        }

        [Test]
        public void HeaderOnlyFileReturnsWithoutSubmitting()
        {
            File.WriteAllLines(_path, new[] { "address" });

            _geocoding.UploadLargeContactsCsvFile(_path, out var error);

            Assert.That(error, Is.Null);
            Assert.That(_submitted, Is.Empty);
        }

        [TestCase(5)]
        [TestCase(33)]
        public void UploadPreservesRowsWithinEachChunkIncludingTheFinalPartialChunk(int count)
        {
            var addresses = Enumerable.Range(1, count).Select(i => $"Test Street {i}").ToArray();
            File.WriteAllLines(_path, new[] { "address" }.Concat(addresses));

            _geocoding.UploadLargeContactsCsvFile(_path, out var error);

            Assert.That(error, Is.Null);
            // Packages are submitted in parallel. Only the order within each package is guaranteed.
            Assert.That(_submitted.ToArray(), Is.EquivalentTo(addresses.Chunk(_geocoding.CsvChunkSize).ToArray()));
        }
    }
}
