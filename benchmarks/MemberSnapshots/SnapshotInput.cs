using System;
using System.Collections.Generic;
using System.Globalization;

namespace Route4Me.MemberSnapshotBenchmarks
{
    internal static class SnapshotInput
    {
        internal const string FirstKey = "key_00000";
        internal const string EditedValue = "synthetic edited value";

        internal static Dictionary<string, string> Create(int count, bool ignoreCase)
        {
            if (count == -1) return null;
            if (count < -1) throw new ArgumentOutOfRangeException(nameof(count));
            var values = new Dictionary<string, string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var text = new[] { null, "", "café / + & ? # \\\"", "2026-01-02T03:04:05.1234567Z", new string('x', 128) };
            for (var index = 0; index < count; index++)
            {
                var suffix = index.ToString("D5", CultureInfo.InvariantCulture);
                values.Add("key_" + suffix, text[index % text.Length]);
            }
            return values;
        }
    }

    // Consumer-only alternatives. These do not replace or call private SDK implementation.
    internal static class SnapshotCopies
    {
        internal static Dictionary<string, string> Loop(Dictionary<string, string> source)
        {
            if (source == null) return null;
            var result = new Dictionary<string, string>();
            foreach (var pair in source)
                if (pair.Key != null) result.Add(pair.Key, pair.Value ?? string.Empty);
            return result;
        }

        internal static Dictionary<string, string> Presized(Dictionary<string, string> source)
        {
            if (source == null) return null;
            var result = new Dictionary<string, string>(source.Count, StringComparer.Ordinal);
            foreach (var pair in source)
                if (pair.Key != null) result.Add(pair.Key, pair.Value ?? string.Empty);
            return result;
        }

        // The caller must supply normalized values. A public setter cannot assume this precondition.
        internal static Dictionary<string, string> AlreadyNormalized(Dictionary<string, string> source)
        {
            return source == null ? null : new Dictionary<string, string>(source, StringComparer.Ordinal);
        }
    }
}