using System;

using NUnit.Framework;

using Route4MeSDK.QueryTypes.V5;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class TeamCreateValidationTests
    {
        [TestCase(null, "Member type is empty")]
        [TestCase("unknown", "Member type unknown is not valid")]
        public void ReportsErrorsBeforeAndAfterMemberType(string type, string typeMessage)
        {
            var request = new TeamRequest { MemberType = type };

            Assert.That(request.ValidateMemberCreateRequest(out var message), Is.False);
            Assert.That(message.Split(new[] { Environment.NewLine }, StringSplitOptions.None), Is.EqualTo(new[]
            {
                "Member first name is empty", "Member last name is empty", typeMessage,
                "Member email is empty", "Member password is empty", "Member owner ID is empty"
            }));
        }

        [TestCase("unknown", false, "Member type unknown is not valid")]
        [TestCase("SUB_ACCOUNT_PLANNER", true, "")]
        public void FormatsAnIsolatedErrorOrSuccessfulValidation(string type, bool valid, string expected)
        {
            var request = new TeamRequest
            {
                MemberFirstName = "Test",
                MemberLastName = "Member",
                MemberType = type,
                MemberEmail = "member@example.invalid",
                NewPassword = "test-only",
                OwnerMemberId = 1
            };

            Assert.That(request.ValidateMemberCreateRequest(out var message), Is.EqualTo(valid));
            Assert.That(message, Is.EqualTo(expected));
        }
    }
}