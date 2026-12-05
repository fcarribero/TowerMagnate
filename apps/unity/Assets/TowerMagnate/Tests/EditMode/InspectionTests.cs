using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// The inspection builders against what packages/host/src/views/inspect.ts answered on the same
    /// towers, frozen in the fixture section `inspect` (the TypeScript host was removed in project 5). Each view is written back in the shape of the web's
    /// InspectData and compared field by field.
    /// </summary>
    public sealed class InspectionTests
    {
        static readonly string[] Towers = { "every-unit", "vertical-slice" };

        static TowerState LoadState(string name) =>
            EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));

        static readonly string[] Parts = { "saved", "morning" };

        static readonly Dictionary<string, JObject> fixtures = new Dictionary<string, JObject>();
        static readonly Dictionary<string, TowerState> states = new Dictionary<string, TowerState>();

        static JObject Fixture(string name)
        {
            if (!fixtures.TryGetValue(name, out var fixture))
            {
                fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "inspect-" + name + ".json")));
                fixtures[name] = fixture;
            }
            return fixture;
        }

        /// <summary>
        /// The state of a fixture part: the saved state, or the morning one, stepped by the C# engine
        /// to the fixture's step with the fixture's parked cars added (as the generator adds them).
        /// Its own copy, never MorningStates' shared one. Tests only read it.
        /// </summary>
        static TowerState StateOf(string name, string part)
        {
            var key = name + "/" + part;
            if (states.TryGetValue(key, out var state)) return state;
            state = LoadState(name);
            var fixture = (JObject)Fixture(name)[part]!;
            var steps = (int)((double)fixture["step"]! - state.Step);
            if (steps > 0) EngineApi.Step(state, new List<QueuedCommand>(), steps);
            Assert.AreEqual((double)fixture["step"]!, state.Step, key + ": step");
            if (fixture["parked"] is JArray parked)
            {
                foreach (var car in parked)
                {
                    state.Parking.Spaces.Set(JsNumber.ToJsString((double)car["person"]!), (double)car["space"]!);
                }
            }
            states[key] = state;
            return state;
        }

        static List<JObject> Entries(string name, string part, string kind) =>
            ((JArray)Fixture(name)[part]!["entries"]!)
                .Cast<JObject>()
                .Where(entry => (string)entry["target"]!["kind"]! == kind)
                .ToList();

        /// <summary>Builds each target of a kind in both parts of both towers and compares it with the fixture.</summary>
        static void CheckKind(string kind, Func<TowerState, string, JObject?> build, Func<JObject, bool>? only = null)
        {
            var checkedCount = 0;
            foreach (var name in Towers)
            {
                foreach (var part in Parts)
                {
                    var state = StateOf(name, part);
                    foreach (var entry in Entries(name, part, kind))
                    {
                        if (only != null && !only(entry)) continue;
                        var id = (string)entry["target"]!["id"]!;
                        var expected = (JObject)entry["data"]!;
                        var actual = build(state, id);
                        var context = "tower " + name + " (" + part + "), target " + kind + " " + id;
                        if ((string)expected["status"]! == "gone")
                        {
                            Assert.IsNull(actual, context + ": gone");
                        }
                        else
                        {
                            Assert.IsNotNull(actual, context + ": the builder found nothing");
                            JsonCompare.Equal(expected, actual!, context, "");
                        }
                        checkedCount++;
                    }
                }
            }
            Assert.Greater(checkedCount, 0, "the fixtures have " + kind + " entries");
        }

        /// <summary>How many sampled people of a tower's fixture have this field, over both parts.</summary>
        static int PeopleWith(string name, Func<JObject, bool> has) =>
            Parts.Sum(part => Entries(name, part, "person").Count(entry => has((JObject)entry["data"]!)));

        static bool IsSite(JObject entry) => entry["data"]!["details"] is JObject details && (string)details["group"]! == "construction";

        [Test]
        public void UnitViewsMatchTheHost() =>
            CheckKind("unit", (state, id) => Build(state, id, new UnitInspection()), entry => !IsSite(entry));

        [Test]
        public void SiteViewsMatchTheHost() =>
            CheckKind("unit", (state, id) => Build(state, id, new UnitInspection()), IsSite);

        [Test]
        public void PersonViewsMatchTheHost() =>
            CheckKind("person", (state, id) =>
            {
                var view = new PersonInspection();
                return InspectionBuilders.FillPerson(state, id, view) ? InspectionJson.Person(view) : null;
            });

        [Test]
        public void PersonSampleCoversTripsPathsAndParking()
        {
            // The fixture must keep people on a trip, with a path and going to a unit in each tower,
            // and a parked car, or PersonViewsMatchTheHost would pass on those fields unchecked.
            foreach (var name in Towers)
            {
                Assert.Greater(PeopleWith(name, data => data["destination"]!.Type == JTokenType.Object), 0, name + ": trips");
                Assert.Greater(PeopleWith(name, data => data["path"] != null), 0, name + ": paths");
                Assert.Greater(PeopleWith(name, data => data["destination"] is JObject destination && (string)destination["kind"]! == "unit"), 0, name + ": unit destinations");
            }
            Assert.Greater(PeopleWith("every-unit", data => data["parkedIn"] != null), 0, "every-unit: parked cars");
        }

        [Test]
        public void ShaftViewsMatchTheHost() =>
            CheckKind("shaft", (state, id) =>
            {
                var view = new ShaftInspection();
                return InspectionBuilders.FillShaft(state, id, view) ? InspectionJson.Shaft(view) : null;
            });

        [Test]
        public void LobbyViewsMatchTheHost() =>
            CheckKind("lobby", (state, id) =>
            {
                var view = new LobbyInspection();
                return InspectionBuilders.FillLobby(state, id, view) ? InspectionJson.Lobby(view) : null;
            });

        [Test]
        public void RefillingAViewMatchesAFreshOne()
        {
            // A slot reuses its view for whatever unit it watches next: every unit of every-unit,
            // built in turn into one object, still matches the host.
            var state = StateOf("every-unit", "saved");
            var shared = new UnitInspection();
            foreach (var entry in Entries("every-unit", "saved", "unit"))
            {
                var id = (string)entry["target"]!["id"]!;
                var actual = Build(state, id, shared);
                Assert.IsNotNull(actual, id);
                JsonCompare.Equal((JObject)entry["data"]!, actual!, "tower every-unit, reused view, target unit " + id, "");
            }
        }

        static JObject? Build(TowerState state, string id, UnitInspection view) =>
            InspectionBuilders.FillUnit(state, id, view) ? InspectionJson.Unit(view) : null;
    }

    /// <summary>Writes the C# views in the shape of the web's InspectData.</summary>
    static class InspectionJson
    {
        static JToken Nullable(string? value) => value == null ? JValue.CreateNull() : new JValue(value);

        static JToken Nullable(double? value) => value == null ? JValue.CreateNull() : new JValue(value.Value);

        static JToken Nullable(int? value) => value == null ? JValue.CreateNull() : new JValue(value.Value);

        static JArray Strings(IEnumerable<string> values) => new JArray(values.Select(value => (object)value).ToArray());

        static JArray Numbers(IEnumerable<double> values) => new JArray(values.Select(value => (object)value).ToArray());

        static JArray Upgrades(IEnumerable<UpgradeView> upgrades) => new JArray(upgrades.Select(upgrade => new JObject
        {
            ["id"] = upgrade.Id,
            ["level"] = upgrade.Level,
            ["maxLevel"] = upgrade.MaxLevel,
            ["nextPrice"] = Nullable(upgrade.NextPrice),
        }).ToArray());

        public static JObject Unit(UnitInspection view)
        {
            var result = new JObject
            {
                ["kind"] = "unit",
                ["id"] = view.Id,
                ["status"] = "ok",
                ["name"] = Nullable(view.Name),
                ["type"] = view.Type,
                ["level"] = view.Level,
                ["from"] = view.From,
                ["to"] = view.To,
                ["details"] = view.HasDetails ? Details(view.Details) : JValue.CreateNull(),
                ["upgrades"] = Upgrades(view.Upgrades),
            };
            if (!view.IsSite) result["inside"] = Strings(view.Inside);
            if (view.HasFinances)
            {
                result["finances"] = new JObject
                {
                    ["thisWeek"] = Week(view.Finances.ThisWeek),
                    ["lastWeek"] = view.Finances.HasLastWeek ? Week(view.Finances.LastWeek) : JValue.CreateNull(),
                };
            }
            return result;
        }

        static JObject Week(FinanceWeekView week)
        {
            var income = new JObject();
            foreach (var pair in week.Income) income[pair.Key] = pair.Value;
            var expenses = new JObject();
            foreach (var pair in week.Expenses) expenses[pair.Key] = pair.Value;
            return new JObject { ["weekStartStep"] = week.WeekStartStep, ["income"] = income, ["expenses"] = expenses };
        }

        static void Pricing(JObject result, UnitDetails details, bool withScore)
        {
            result["price"] = details.Price;
            result["appraisal"] = details.Appraisal;
            result["priceBand"] = details.PriceBand;
            result["priceMin"] = details.PriceMin;
            result["priceMax"] = details.PriceMax;
            result["priceStep"] = details.PriceStep;
            if (withScore) result["occupantScore"] = details.OccupantScore;
        }

        static JObject Parts(EvaluationPartsView parts) => new JObject
        {
            ["occupantScore"] = parts.OccupantScore,
            ["fairPrice"] = parts.FairPrice,
            ["noisy"] = parts.Noisy,
            ["mainCause"] = Nullable(parts.MainCause),
            ["neighborPull"] = parts.NeighborPull,
            ["parking"] = Nullable(parts.Parking),
            ["synergies"] = Strings(parts.Synergies),
        };

        static JObject Details(UnitDetails details)
        {
            var result = new JObject { ["group"] = details.Group };
            switch (details.Group)
            {
                case UnitDetails.Lease:
                    result["state"] = details.State;
                    result["persons"] = details.Persons;
                    result["capacity"] = details.Capacity;
                    result["evaluation"] = Nullable(details.Evaluation);
                    Pricing(result, details, true);
                    result["listed"] = details.Listed;
                    result["weeklyRent"] = Nullable(details.WeeklyRent);
                    result["nextPaymentStep"] = Nullable(details.NextPaymentStep);
                    result["workers"] = Strings(details.Workers);
                    result["customers"] = Strings(details.Customers);
                    result["evaluationParts"] = Parts(details.EvaluationParts);
                    break;
                case UnitDetails.Condo:
                    result["state"] = details.State;
                    result["residents"] = Strings(details.Residents);
                    result["residentCount"] = details.ResidentCount;
                    result["capacity"] = details.Capacity;
                    result["evaluation"] = Nullable(details.Evaluation);
                    Pricing(result, details, true);
                    result["listed"] = details.Listed;
                    result["nextEvaluationStep"] = Nullable(details.NextEvaluationStep);
                    result["evaluationParts"] = Parts(details.EvaluationParts);
                    break;
                case UnitDetails.Hotel:
                    result["state"] = details.State;
                    result["guests"] = details.Guests;
                    result["tenants"] = Strings(details.Tenants);
                    result["capacity"] = details.Capacity;
                    result["evaluation"] = Nullable(details.Evaluation);
                    Pricing(result, details, true);
                    result["checkoutStep"] = Nullable(details.CheckoutStep);
                    result["evaluationParts"] = Parts(details.EvaluationParts);
                    break;
                case UnitDetails.Cinema:
                    result["filmWeek"] = Nullable(details.FilmWeek);
                    result["filmAgeDays"] = Nullable(details.FilmAgeDays);
                    result["workers"] = Strings(details.Workers);
                    result["customers"] = Strings(details.Customers);
                    break;
                case UnitDetails.Cleaning:
                    result["workers"] = Strings(details.Workers);
                    break;
                case UnitDetails.Security:
                    result["officers"] = Strings(details.Officers);
                    break;
                case UnitDetails.Parking:
                    result["state"] = details.State;
                    result["holder"] = Nullable(details.Holder);
                    result["holderKind"] = Nullable(details.HolderKind);
                    result["holderUnitId"] = Nullable(details.HolderUnitId);
                    result["price"] = details.Price;
                    result["priceMin"] = details.PriceMin;
                    result["priceMax"] = details.PriceMax;
                    result["priceStep"] = details.PriceStep;
                    break;
                case UnitDetails.Visit:
                    result["workers"] = Strings(details.Workers);
                    result["customers"] = Strings(details.Customers);
                    break;
                case UnitDetails.Venue:
                    result["served"] = details.Served;
                    result["opens"] = details.Opens;
                    result["closes"] = details.Closes;
                    result["resultToday"] = details.ResultToday;
                    result["today"] = Numbers(details.Today);
                    result["average"] = Numbers(details.Average);
                    result["workers"] = Strings(details.Workers);
                    result["workersInside"] = details.WorkersInside;
                    result["customers"] = Strings(details.Customers);
                    result["inside"] = details.Inside;
                    result["hours"] = new JObject { ["open"] = details.HoursOpen, ["close"] = details.HoursClose };
                    result["enabled"] = details.Enabled;
                    result["activeToday"] = details.ActiveToday;
                    break;
                case UnitDetails.Construction:
                    if (details.HasPricing) Pricing(result, details, false);
                    if (details.HasListed) result["listed"] = details.Listed;
                    result["priority"] = details.Priority;
                    break;
                case UnitDetails.Service:
                    result["upkeep"] = details.Upkeep;
                    if (details.HasWorkers) result["workers"] = Strings(details.Workers);
                    if (details.Crew != null) result["crew"] = details.Crew.Value;
                    if (details.HasCalm) result["calm"] = new JObject { ["factor"] = details.CalmFactor, ["cells"] = details.CalmCells };
                    if (details.NoiseKeep != null) result["noiseKeep"] = details.NoiseKeep.Value;
                    if (details.HasSynergy)
                    {
                        result["synergy"] = new JObject
                        {
                            ["targets"] = Strings(details.SynergyTargets),
                            ["levels"] = details.SynergyLevels,
                            ["cells"] = details.SynergyCells,
                            ["percent"] = details.SynergyPercent,
                            ["lifted"] = details.SynergyLifted,
                        };
                    }
                    if (details.DailyIncome != null) result["dailyIncome"] = details.DailyIncome.Value;
                    if (details.DailyReputation != null) result["dailyReputation"] = details.DailyReputation.Value;
                    if (details.HasRamp) result["ramp"] = new JObject { ["connected"] = details.RampConnected, ["spaces"] = details.RampSpaces };
                    if (details.ServesPeople != null) result["servesPeople"] = details.ServesPeople.Value;
                    if (details.VisitorFactor != null) result["visitorFactor"] = details.VisitorFactor.Value;
                    break;
                case UnitDetails.Housekeeping:
                    result["maidsWorking"] = details.MaidsWorking;
                    result["maids"] = details.Maids;
                    result["workers"] = Strings(details.Workers);
                    result["dirtyRooms"] = details.DirtyRooms;
                    break;
                default:
                    result["unknownGroup"] = true;
                    break;
            }
            return result;
        }

        public static JObject Person(PersonInspection view)
        {
            var causes = new JObject();
            foreach (var pair in view.StressCauses) causes[pair.Key] = pair.Value;
            JToken destination = JValue.CreateNull();
            if (view.HasDestination)
            {
                destination = view.DestinationKind == "unit"
                    ? new JObject { ["kind"] = "unit", ["unitId"] = view.DestinationUnitId, ["level"] = view.DestinationLevel }
                    : new JObject { ["kind"] = view.DestinationKind };
            }
            var result = new JObject
            {
                ["kind"] = "person",
                ["id"] = view.Id,
                ["status"] = "ok",
                ["name"] = Nullable(view.Name),
                ["personKind"] = view.PersonKind,
                ["state"] = view.State,
                ["destination"] = destination,
                ["stressScore"] = view.StressScore,
                ["stress"] = view.Stress,
                ["stressCauses"] = causes,
                ["homeUnitId"] = Nullable(view.HomeUnitId),
                ["sinceStep"] = Nullable(view.SinceStep),
                ["tripsToday"] = view.TripsToday,
            };
            if (view.ParkedIn != null) result["parkedIn"] = view.ParkedIn;
            if (view.Path.Count > 0)
            {
                result["path"] = new JArray(view.Path.Select(cell => new JObject { ["level"] = cell.Level, ["x"] = cell.X }).ToArray());
            }
            return result;
        }

        public static JObject Shaft(ShaftInspection view)
        {
            JArray Bands(IEnumerable<ScheduleBand> bands) => new JArray(bands.Select(band => new JObject
            {
                ["mode"] = band.Mode,
                ["dwellSeconds"] = band.DwellSeconds,
                ["responseDistance"] = band.ResponseDistance,
            }).ToArray());

            return new JObject
            {
                ["kind"] = "shaft",
                ["id"] = view.Id,
                ["status"] = "ok",
                ["type"] = view.Type,
                ["bottom"] = view.Bottom,
                ["top"] = view.Top,
                ["stops"] = new JArray(view.Stops.Select(stop => (object)stop).ToArray()),
                ["cars"] = new JArray(view.Cars.Select(car => new JObject { ["index"] = car.Index, ["homeLevel"] = car.HomeLevel, ["load"] = car.Load }).ToArray()),
                ["schedule"] = new JObject { ["weekday"] = Bands(view.Weekday), ["weekend"] = Bands(view.Weekend) },
                ["enabled"] = view.Enabled,
            };
        }

        public static JObject Lobby(LobbyInspection view) => new JObject
        {
            ["kind"] = "lobby",
            ["id"] = view.Id,
            ["status"] = "ok",
            ["level"] = view.Level,
            ["height"] = view.Height,
            ["from"] = view.From,
            ["to"] = view.To,
            ["upgrades"] = Upgrades(view.Upgrades),
        };
    }

    /// <summary>Compares two JSON trees: the same keys, the same array lengths, equal values. Numbers compare as doubles.</summary>
    static class JsonCompare
    {
        public static void Equal(JToken expected, JToken actual, string context, string path)
        {
            var where = context + ", field " + (path.Length == 0 ? "(root)" : path);
            if (expected.Type == JTokenType.Object)
            {
                Assert.AreEqual(JTokenType.Object, actual.Type, where + ": an object");
                var left = (JObject)expected;
                var right = (JObject)actual;
                var leftKeys = left.Properties().Select(property => property.Name).OrderBy(key => key, StringComparer.Ordinal).ToArray();
                var rightKeys = right.Properties().Select(property => property.Name).OrderBy(key => key, StringComparer.Ordinal).ToArray();
                CollectionAssert.AreEqual(leftKeys, rightKeys, where + ": keys");
                foreach (var key in leftKeys) Equal(left[key]!, right[key]!, context, path.Length == 0 ? key : path + "." + key);
                return;
            }
            if (expected.Type == JTokenType.Array)
            {
                Assert.AreEqual(JTokenType.Array, actual.Type, where + ": an array");
                var left = (JArray)expected;
                var right = (JArray)actual;
                Assert.AreEqual(left.Count, right.Count, where + ": length");
                for (var index = 0; index < left.Count; index++) Equal(left[index], right[index], context, path + "[" + index + "]");
                return;
            }
            if (expected.Type == JTokenType.Integer || expected.Type == JTokenType.Float)
            {
                Assert.IsTrue(actual.Type == JTokenType.Integer || actual.Type == JTokenType.Float, where + ": a number, got " + actual.Type);
                Assert.AreEqual((double)expected, (double)actual, 1e-9 * Math.Max(1, Math.Abs((double)expected)), where);
                return;
            }
            if (expected.Type == JTokenType.Null)
            {
                Assert.AreEqual(JTokenType.Null, actual.Type, where + ": null, got " + actual);
                return;
            }
            Assert.AreEqual(expected.Type, actual.Type, where + ": type");
            Assert.AreEqual(((JValue)expected).Value, ((JValue)actual).Value, where);
        }
    }
}
