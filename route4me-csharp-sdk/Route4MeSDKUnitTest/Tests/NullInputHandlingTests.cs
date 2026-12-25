using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.FastProcessing;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

using AddressBookContact = Route4MeSDK.DataTypes.V5.AddressBookContact;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class NullInputHandlingTests
    {
        private string _scratchDirectory;
        private string _previousDirectory;
        private Dictionary<string, string> _previousMapping;

        [SetUp]
        public void CreateIsolatedScratchDirectory()
        {
            _previousDirectory = Directory.GetCurrentDirectory();
            _previousMapping = FastFileReading.csvAddressMapping;
            _scratchDirectory = Path.Combine(Path.GetTempPath(), "route4me-null-inputs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchDirectory);
        }

        [TearDown]
        public void RestoreProcessState()
        {
            Directory.SetCurrentDirectory(_previousDirectory);
            FastFileReading.csvAddressMapping = _previousMapping;
            Directory.Delete(_scratchDirectory, true);
        }

        [Test]
        public void MissingServiceTimeMapReturnsNull()
        {
            Assert.That(ServiceTimeUtils.GetServiceTimeByAddressType("delivery", null), Is.Null);
        }

        [Test]
        public void MissingServiceTimeEntryReturnsNull()
        {
            Assert.That(ServiceTimeUtils.GetServiceTimeByAddressType("missing",
                new Dictionary<string, int> { { "delivery", 30 } }), Is.Null);
        }

        [Test]
        public void ExistingServiceTimeEntryIsPreserved()
        {
            Assert.That(ServiceTimeUtils.GetServiceTimeByAddressType("delivery",
                new Dictionary<string, int> { { "delivery", 30 } }), Is.EqualTo(30));
        }

        [TestCase(null, false, TestName = "NullScheduleDateIsInvalid")]
        [TestCase("invalid", false, TestName = "MalformedScheduleDateIsInvalid")]
        [TestCase("2027-01-15", true, TestName = "ValidScheduleDateRemainsValid")]
        public void ScheduleDateValidationHandlesMissingInput(string value, bool expected)
        {
            Assert.That(new Schedule().ValidateScheduleFrom(value), Is.EqualTo(expected));
        }

        [Test]
        public void SyncTelematicsNullParametersNameTheArgument()
        {
            var manager = new TelematicsManagerV5("unused");
            var error = Assert.Throws<ArgumentNullException>(() => manager.GetTelematicsConnectionByToken(null, out _));
            Assert.That(error.ParamName, Is.EqualTo("connectionParams"));
        }

        [Test]
        public void AsyncTelematicsNullParametersNameTheArgument()
        {
            var manager = new TelematicsManagerV5("unused");
            var error = Assert.Throws<ArgumentNullException>(() => { _ = manager.GetTelematicsConnectionByTokenAsync(null); });
            Assert.That(error.ParamName, Is.EqualTo("connectionParams"));
        }

        [TestCase(null, null, TestName = "MissingConfigurationFileReturnsNull")]
        [TestCase("{}", null, TestName = "MissingSettingsSectionReturnsNull")]
        [TestCase("{\"settings\":null}", null, TestName = "NullSettingsSectionReturnsNull")]
        [TestCase("{\"settings\":{}}", null, TestName = "EmptySettingsSectionReturnsNull")]
        [TestCase("{\"settings\":{\"key\":\"fixture-value\"}}", "fixture-value", TestName = "ExistingSettingIsPreserved")]
        [TestCase("{\"settings\":{\"other\":\"fixture-value\"}}", null, TestName = "MissingSettingKeyReturnsNull")]
        public void SettingsLookupHandlesAbsentDictionary(string json, string expected)
        {
            Directory.SetCurrentDirectory(_scratchDirectory);
            if (json != null) File.WriteAllText(Path.Combine(_scratchDirectory, "appsettings.json"), json);
            Assert.That(R4MeUtils.ReadSetting("key"), Is.EqualTo(expected));
        }

        [TestCase("MissingProperty", false, TestName = "UnknownMandatoryFieldReturnsValidationError")]
        [TestCase(null, false, TestName = "NullMandatoryFieldReturnsValidationError")]
        [TestCase("CachedLat", true, TestName = "KnownMandatoryFieldRemainsValid")]
        public void MandatoryFieldLookupHandlesUnknownProperties(string field, bool valid)
        {
            var validator = new FastValidateData("unused") { MandatoryFields = new[] { field } };
            var method = typeof(FastValidateData).GetMethod("ValidateContact", BindingFlags.Instance | BindingFlags.NonPublic);
            var errors = (List<string>)method.Invoke(validator, new object[]
            {
                new AddressBookContact { Address1 = "fixture address", CachedLat = 40.5 }
            });
            Assert.That(errors.Count, Is.EqualTo(valid ? 0 : 1));
            if (!valid) Assert.That(errors[0], Does.StartWith("Unknown mandatory contact field:"));
        }

        [TestCase("MissingProperty", false, TestName = "UnknownCsvMappingReturnsError")]
        [TestCase(null, false, TestName = "NullCsvMappingReturnsError")]
        [TestCase("Address1", true, TestName = "KnownCsvMappingStillReadsContact")]
        public void CsvMappingHandlesUnknownProperties(string property, bool valid)
        {
            FastFileReading.csvAddressMapping = new Dictionary<string, string> { { "address", property } };
            var path = Path.Combine(_scratchDirectory, "contacts.csv");
            File.WriteAllText(path, "address\r\nfixture address\r\n");
            var reader = new FastFileReading();
            List<AddressBookContact> contacts = null;
            reader.CsvFileChunkIsReady += (sender, args) => contacts = args.CurrentChunk;
            reader.readingChunksFromLargeCsvFile(path, out var error);
            if (valid)
            {
                Assert.That(error, Is.Null);
                Assert.That(contacts, Has.Count.EqualTo(1));
                Assert.That(contacts[0].Address1, Is.EqualTo("fixture address"));
            }
            else
            {
                Assert.That(error, Is.EqualTo("The CSV address mapping for address does not name a contact property."));
                Assert.That(contacts, Is.Null);
            }
        }
    }
}