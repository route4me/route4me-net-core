using System.Collections.Generic;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

namespace Route4Me.MemberSnapshotBenchmarks
{
    // Shared by the untimed verifier and opt-in workload entry points.
    internal static class MemberOperations
    {
        internal static Dictionary<string, string> Read(MemberParametersV4 member) => member.custom_data;
        internal static Dictionary<string, string> Read(TeamResponse member) => member.CustomData;
        internal static void Write(MemberParametersV4 member, Dictionary<string, string> values) => member.custom_data = values;
        internal static void Write(TeamResponse member, Dictionary<string, string> values) => member.CustomData = values;

        internal static void EditAssign(MemberParametersV4 member)
        {
            var values = member.custom_data ?? new Dictionary<string, string>();
            values[SnapshotInput.FirstKey] = SnapshotInput.EditedValue;
            member.custom_data = values;
        }

        internal static void EditAssign(TeamResponse member)
        {
            var values = member.CustomData ?? new Dictionary<string, string>();
            values[SnapshotInput.FirstKey] = SnapshotInput.EditedValue;
            member.CustomData = values;
        }
    }
}