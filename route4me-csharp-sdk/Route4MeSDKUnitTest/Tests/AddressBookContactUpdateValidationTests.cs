using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public partial class AddressBookContactUpdateValidationTests
    {
        private readonly Route4MeManager _manager = new Route4MeManager("unused");

#pragma warning disable CS0618 // Exercise the public V4 overloads kept for existing clients.
        [TestCase(true)]
        [TestCase(false)]
        public async Task RejectsMissingContactBeforeSending(bool missingModified)
        {
            var contact = new AddressBookContact { AddressId = 123 };
            var modified = missingModified ? null : contact;
            var initial = missingModified ? contact : null;

            var result = _manager.UpdateAddressBookContact(modified, initial, out var error);
            var asyncResult = await _manager.UpdateAddressBookContactAsync(modified, initial);

            Assert.That(result, Is.Null);
            Assert.That(error, Is.EqualTo("The initial and modified contacts should not be null"));
            Assert.That(asyncResult.Item1, Is.Null);
            Assert.That(asyncResult.Item2, Is.EqualTo(error));
        }

        [Test]
        public async Task UnchangedContactDoesNotRequireAnUpdate()
        {
            var contact = new AddressBookContact { AddressId = 123 };
            var result = _manager.UpdateAddressBookContact(contact, contact, out var error);
            var asyncResult = await _manager.UpdateAddressBookContactAsync(contact, contact);

            Assert.That(result, Is.Null);
            Assert.That(error, Is.Empty);
            Assert.That(asyncResult.Item1, Is.Null);
            Assert.That(asyncResult.Item2, Is.Empty);
        }

        [Test]
        public async Task SelectedFieldsRequireAContactId()
        {
            var contact = new AddressBookContact { FirstName = "Updated" };
            var fields = new List<string> { nameof(AddressBookContact.FirstName) };
            var result = _manager.UpdateAddressBookContact(contact, fields, out var error);
            var asyncResult = await _manager.UpdateAddressBookContactAsync(contact, fields);

            Assert.That(result, Is.Null);
            Assert.That(error, Is.EqualTo("A contact ID is required for a partial update"));
            Assert.That(asyncResult.Item1, Is.Null);
            Assert.That(asyncResult.Item2, Is.EqualTo(error));
        }
#pragma warning restore CS0618
    }
}