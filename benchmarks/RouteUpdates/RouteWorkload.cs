using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.DataTypes;

namespace Route4Me.RouteUpdateBenchmarks
{
    internal sealed class RouteWorkload
    {
        internal const string RouteId = "fixture-route";
        private readonly Address[] _original;
        private readonly Address[] _edits;
        private readonly Address[] _expected;
        private readonly List<ExpectedWrite> _writes = new List<ExpectedWrite>();
        private readonly DataObjectRoute _route = new DataObjectRoute { RouteId = RouteId };
        private readonly DataObjectRoute _initial = new DataObjectRoute { RouteId = RouteId };
        private readonly Route4MeManager _manager;
        private readonly bool _verifyWire;

        internal RouteWorkload(int size, EditBatch batch, MatchPattern pattern, bool verifyWire)
        {
            _verifyWire = verifyWire;
            var stops = Enumerable.Range(0, size).Select(i => Stop(1000 + i, $"stop-{i}", "original")).ToArray();
            if (pattern == MatchPattern.RepeatedText) stops[size - 1].AddressString = stops[0].AddressString;
            if (pattern == MatchPattern.NullId) stops[size - 1].RouteDestinationId = null;
            if (pattern == MatchPattern.NullText)
            {
                stops[0].AddressString = string.Empty;
                stops[1].AddressString = null;
                stops[size - 1].AddressString = null;
            }
            // Independent expected values must survive a change that mutates caller-owned address objects.
            _expected = stops.Select(stop => Stop(stop.RouteDestinationId, stop.AddressString, stop.Alias)).ToArray();
            var original = new List<Address>(stops);
            var edits = new List<Address>();
            var count = batch == EditBatch.Single ? 1 : size / 4;
            for (var i = 0; i < count; i++)
            {
                var target = size - 1 - i;
                var stop = stops[target];
                long? id = stop.RouteDestinationId;
                var name = stop.AddressString;
                var alias = stop.Alias;
                switch (pattern)
                {
                    case MatchPattern.ById:
                        break;
                    case MatchPattern.DuplicateId:
                        original.Add(Stop(id, "discarded original", "discarded"));
                        break;
                    case MatchPattern.Missing:
                        id = 9000 + i;
                        name = $"missing-{i}";
                        break;
                    case MatchPattern.CaseMismatch:
                        id = 9000 + i;
                        name = name.ToUpperInvariant();
                        break;
                    case MatchPattern.Fallback:
                        id = 9000 + i;
                        alias = $"edit-{i}";
                        break;
                    case MatchPattern.IdBeforeText:
                    case MatchPattern.NullId:
                        // The edited text matches row zero, while its ID points elsewhere.
                        name = stops[0].AddressString;
                        alias = $"edit-{i}";
                        break;
                    case MatchPattern.NullText:
                        // Null falls back to the first null address string. The earlier empty string is distinct.
                        target = 1;
                        id = 9000 + i;
                        name = null;
                        alias = $"edit-{i}";
                        break;
                    case MatchPattern.RepeatedText:
                        // Each different missing ID falls back to the first of two equal texts.
                        // The later lookup must see the result installed by the previous write.
                        target = 0;
                        id = 9000 + i;
                        name = stops[0].AddressString;
                        alias = $"edit-{i}";
                        break;
                }

                var edit = Stop(id, name, alias);
                edits.Add(edit);
                if (pattern == MatchPattern.DuplicateId) edits.Add(Stop(id, "discarded edit", "discarded"));

                if (alias != "original")
                {
                    var previous = _expected[target];
                    var body = new JObject { ["alias"] = alias };
                    if (previous.RouteDestinationId != id) body["route_destination_id"] = id;
                    if (previous.AddressString != name) body["address"] = name;
                    _writes.Add(new ExpectedWrite(edit, body));
                    _expected[target] = Stop(id, name, alias);
                }
            }

            _original = original.ToArray();
            _edits = edits.ToArray();
            RouteTransport.Install();
            _manager = new Route4MeManager("fixture");
        }

        private static Address Stop(long? id, string name, string alias) =>
            new Address { RouteDestinationId = id, AddressString = name, Alias = alias };

        private void Reset()
        {
            // The SDK replaces both address arrays during a call. Restore the original inputs each time.
            _route.Addresses = _edits;
            _initial.Addresses = _original;
            RouteTransport.Begin(_writes, _verifyWire);
        }

        internal DataObjectRoute Run()
        {
            Reset();
            var result = _manager.UpdateRoute(_route, _initial, out var error);
            return Completed(result, error);
        }

        internal async Task<DataObjectRoute> RunAsync()
        {
            Reset();
            var result = await _manager.UpdateRouteAsync(_route, _initial).ConfigureAwait(false);
            return Completed(result.Item1, result.Item2);
        }

        private DataObjectRoute Completed(DataObjectRoute result, string error)
        {
            if (result == null || !string.IsNullOrEmpty(error) || RouteTransport.RequestCount != _writes.Count)
                throw new InvalidOperationException("The public update did not complete its expected request sequence.");
            return result;
        }

        internal void Verify(DataObjectRoute result)
        {
            if (result.RouteId != RouteId || result.Addresses.Length != _expected.Length)
                throw new InvalidOperationException("The returned route or number of stops changed.");
            for (var i = 0; i < _expected.Length; i++)
            {
                var actual = result.Addresses[i];
                var expected = _expected[i];
                if (actual.RouteDestinationId != expected.RouteDestinationId || actual.AddressString != expected.AddressString ||
                    actual.Alias != expected.Alias || actual.SequenceNo != expected.SequenceNo || actual.IsDepot != expected.IsDepot)
                    throw new InvalidOperationException($"Returned stop {i} differs from the expected projection.");
            }
        }
    }
}