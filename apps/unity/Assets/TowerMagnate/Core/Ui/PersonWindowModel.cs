using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>A unit as the person window names it: its own name or null, its type and its level.</summary>
    public struct NamedUnit
    {
        public string? Name;
        public string Type;
        public int Level;

        public NamedUnit(string? name, string type, int level)
        {
            Name = name;
            Type = type;
            Level = level;
        }
    }

    /// <summary>Stress as a bar from 0 to 10: how full, its color (0xRRGGBB) and the score in numbers.</summary>
    public struct StressBarView
    {
        public double Fill;
        public uint Color;
        public string Text;
    }

    /// <summary>What weighs most on a person lately, heaviest first, and what they are happy with; three of each at most.</summary>
    public sealed class StressReasonsView
    {
        public readonly List<string> Unhappy = new List<string>();
        public readonly List<string> Happy = new List<string>();
    }

    /// <summary>Vive en, Trabaja en or Se aloja en, and the unit.</summary>
    public struct HomeRowView
    {
        public string Label;
        public string Value;
        public string UnitId;
    }

    /// <summary>The follow button: Seguir, or Dejar de seguir while followed; disabled with a reason, or without one once the person is gone.</summary>
    public struct FollowView
    {
        public string Label;
        public bool Active;
        public bool Disabled;
        public string? Reason;
    }

    /// <summary>What a biography is drawn from.</summary>
    public struct BioFacts
    {
        public string Id;
        public string Kind;
        /// <summary>When the person's stay in the tower started; null when unknown.</summary>
        public double? SinceStep;
        /// <summary>Trips the person finished since today's 00:00.</summary>
        public int TripsToday;
        public double Step;
    }

    /// <summary>
    /// The person window's and Personas seguidas' words and numbers, a port of the web's
    /// <c>ui/person/personWindowModel.ts</c> and <c>personBio.ts</c>, and the look a portrait draws.
    /// Every text comes from the string table.
    /// </summary>
    public static class PersonWindowModel
    {
        /// <summary>The stress colors (the web client's STRESS_INK, STRESS_PINK and STRESS_RED). PeopleCommon.hlsl repeats the pink and the red.</summary>
        public const uint StressInk = 0x141218;
        public const uint StressPink = 0xf07aa8;
        public const uint StressRed = 0xd81e2a;

        public const string Normal = "normal";
        public const string Stressed = "stressed";
        public const string VeryStressed = "veryStressed";

        /// <summary>MAX_FOLLOWED_PEOPLE.</summary>
        public const int MaxFollowed = FollowedBlock.MaxPeople;

        const string FollowLimitKey = "error.FOLLOW_LIMIT";
        const string FollowKey = "window.person.follow";
        const string UnfollowKey = "window.person.unfollow";
        const string NeedsNameKey = "window.person.needsName";
        const string NoneKey = "window.unit.none";
        const string LeavingKey = "window.person.leavingTower";
        const string ParkedKey = "window.person.happy.parked";
        const string CalmKey = "window.person.happy.calm";
        const string CalmCause = "calm";

        /// <summary>A cause weighs on the person when it is at least this share of their stress and a full minute.</summary>
        const double UnhappyShare = 0.1;
        /// <summary>A cause pleases the person when it is less than this share of their stress.</summary>
        const double HappyShare = 0.05;
        public const int MostReasons = 3;

        const int HobbyCount = 12;
        const int TownCount = 12;
        const int JobCount = 10;
        const double StepsPerDay = 24 * TowerMagnate.Engine.Calendar.StepsPerHour;

        /// <summary>BURDENS, in the web's order; the last two never please anyone by their absence.</summary>
        static readonly string[] Burdens = { "wait", "ride", "stairs", "queue", "noRoute", "walk", "noise", "dirt", "parking", "parkingPrice" };

        static readonly Dictionary<string, string> HomeRowKeys = new Dictionary<string, string>
        {
            ["resident"] = "window.person.livesIn",
            ["child"] = "window.person.livesIn",
            ["officeWorker"] = "window.person.worksIn",
            ["hotelGuest"] = "window.person.staysIn",
            ["doctor"] = "window.person.worksIn",
        };

        /// <summary>The kind's name: "Oficinista", "Seguridad".</summary>
        public static string KindName(StringTable strings, string kind) => strings.Get("value.person." + kind);

        /// <summary>The window's title: the person's name, or the kind's name when unnamed.</summary>
        public static string PersonTitle(StringTable strings, string kind, string? name) => name ?? KindName(strings, kind);

        /// <summary>The unit as the window names it: its own name or its type, then the level ("Oficina · Piso 3").</summary>
        public static string UnitLabel(StringTable strings, NamedUnit unit) =>
            strings.Format(StringKeys.UnitTitle, ("type", unit.Name ?? UnitWindowModel.TypeName(strings, unit.Type)), ("level", UnitWindowModel.LevelText(strings, unit.Level)));

        /// <summary>The tower palette color of a stress level, for the squares of Personas seguidas.</summary>
        public static uint StressColor(string level)
        {
            switch (level)
            {
                case Stressed: return StressPink;
                case VeryStressed: return StressRed;
                default: return StressInk;
            }
        }

        /// <summary>The stress level of a 0 to 10 score, as the engine's thresholds draw it (PeopleViews.StressLevel).</summary>
        public static string StressLevelOf(double score)
        {
            if (score >= Balance.StressScoreRedFrom) return VeryStressed;
            if (score >= Balance.StressScorePinkFrom) return Stressed;
            return Normal;
        }

        /// <summary>Stress as a bar from 0 to 10 with the score in numbers; no levels, no thresholds.</summary>
        public static StressBarView StressBar(StringTable strings, double score)
        {
            var fill = Math.Min(1, Math.Max(0, score / Balance.StressScoreMax));
            return new StressBarView { Fill = fill, Color = InkToRed(fill), Text = UiFormat.Stress(strings, score) };
        }

        /// <summary>The color between ink and red that a share of the scale gets, each channel rounded as Math.round.</summary>
        static uint InkToRed(double share)
        {
            uint color = 0;
            for (var shift = 16; shift >= 0; shift -= 8)
            {
                var from = (StressInk >> shift) & 0xff;
                var to = (StressRed >> shift) & 0xff;
                var value = (uint)Math.Floor(from + ((double)to - from) * share + 0.5);
                color |= value << shift;
            }
            return color;
        }

        static double Cause(IReadOnlyDictionary<string, double> causes, string cause) => causes.TryGetValue(cause, out var minutes) ? minutes : 0;

        /// <summary>
        /// The main reasons a person is unhappy and the things they are happy with, from the minutes
        /// of stress felt lately for each cause. Nothing is listed before the person has felt any stress.
        /// </summary>
        public static StressReasonsView StressReasons(StringTable strings, IReadOnlyDictionary<string, double> causes, bool parked = false)
        {
            var view = new StressReasonsView();
            var total = 0.0;
            foreach (var cause in Burdens) total += Cause(causes, cause);
            var calm = Cause(causes, CalmCause);
            if (total <= 0 && calm <= 0)
            {
                if (parked) view.Happy.Add(strings.Get(ParkedKey));
                return view;
            }
            var unhappy = new List<string>();
            foreach (var cause in Burdens)
            {
                var minutes = Cause(causes, cause);
                if (minutes >= 1 && minutes >= total * UnhappyShare) unhappy.Add(cause);
            }
            // A stable sort, heaviest first, as Array.prototype.sort.
            StableSort(unhappy, (a, b) => Cause(causes, b).CompareTo(Cause(causes, a)));
            for (var index = 0; index < unhappy.Count && index < MostReasons; index++) view.Unhappy.Add(strings.Get("window.person.unhappy." + unhappy[index]));

            var happy = new List<string>();
            if (parked) happy.Add(strings.Get(ParkedKey));
            if (calm >= 1) happy.Add(strings.Get(CalmKey));
            var light = new List<string>();
            foreach (var cause in Burdens)
            {
                if (cause == "parking" || cause == "parkingPrice") continue;
                var minutes = Cause(causes, cause);
                if (minutes < total * HappyShare || minutes < 1) light.Add(cause);
            }
            StableSort(light, (a, b) => Cause(causes, a).CompareTo(Cause(causes, b)));
            foreach (var cause in light) happy.Add(strings.Get("window.person.happy." + cause));
            for (var index = 0; index < happy.Count && index < MostReasons; index++) view.Happy.Add(happy[index]);
            return view;
        }

        static void StableSort(List<string> items, Comparison<string> compare)
        {
            // Insertion sort: a handful of causes, and equal ones keep their order.
            for (var index = 1; index < items.Count; index++)
            {
                var item = items[index];
                var at = index - 1;
                while (at >= 0 && compare(items[at], item) > 0)
                {
                    items[at + 1] = items[at];
                    at--;
                }
                items[at + 1] = item;
            }
        }

        /// <summary>What the person is doing; unit is the unit they are in, when there is one. A courier on foot is delivering.</summary>
        public static string StateText(StringTable strings, string state, NamedUnit? unit, string? kind = null)
        {
            if (kind == "courier" && (state == "walk" || state == "inside")) return strings.Get("value.personState.delivering");
            // A child has no plans: wherever it is on a trip, it is with the adult it follows.
            if (kind == "child" && (state == "walk" || state == "wait" || state == "ride" || state == "stairs")) return strings.Get("value.personState.withAdult");
            switch (state)
            {
                case "walk": return strings.Get("value.personState.walking");
                case "wait": return strings.Get("value.personState.waitingElevator");
                case "ride": return strings.Get("value.personState.riding");
                case "stairs": return strings.Get("value.personState.onStairs");
                case "noRoute": return strings.Get("value.personState.noRoute");
                case "outside": return strings.Get("value.personState.outside");
                case "inside":
                    return unit.HasValue
                        ? strings.Format(StringKeys.PersonStateInUnit, ("unit", unit.Value.Name ?? UnitWindowModel.TypeName(strings, unit.Value.Type)))
                        : strings.Get("value.personState.walking");
                default: return state;
            }
        }

        /// <summary>The unit and level the trip ends in, "Sale de la torre", or "Ninguno" while idle.</summary>
        public static string DestinationText(StringTable strings, PersonInspection person, Func<string, NamedUnit?> unitOf)
        {
            if (!person.HasDestination) return strings.Get(NoneKey);
            if (person.DestinationKind == "exit") return strings.Get(LeavingKey);
            var unit = person.DestinationUnitId == null ? null : unitOf(person.DestinationUnitId);
            return unit.HasValue ? UnitLabel(strings, unit.Value) : UnitWindowModel.LevelText(strings, person.DestinationLevel);
        }

        /// <summary>Vive en, Trabaja en or Se aloja en; none for kinds without a home unit or a unit the tower does not have.</summary>
        public static HomeRowView? HomeRow(StringTable strings, string kind, string? homeUnitId, Func<string, NamedUnit?> unitOf)
        {
            if (homeUnitId == null || !HomeRowKeys.TryGetValue(kind, out var key)) return null;
            var unit = unitOf(homeUnitId);
            if (!unit.HasValue) return null;
            return new HomeRowView { Label = strings.Get(key), Value = UnitLabel(strings, unit.Value), UnitId = homeUnitId };
        }

        /// <summary>Following needs a name and room in the list; unfollowing is always allowed while the person is in the tower.</summary>
        public static FollowView Follow(StringTable strings, bool named, bool isFollowed, int followedCount, bool gone)
        {
            if (isFollowed) return new FollowView { Label = strings.Get(UnfollowKey), Active = true, Disabled = gone };
            var label = strings.Get(FollowKey);
            if (!named) return new FollowView { Label = label, Disabled = true, Reason = gone ? null : strings.Get(NeedsNameKey) };
            if (followedCount >= MaxFollowed) return new FollowView { Label = label, Disabled = true, Reason = gone ? null : strings.Get(FollowLimitKey) };
            return new FollowView { Label = label, Disabled = gone };
        }

        /// <summary>"Personas seguidas (3 de 20)".</summary>
        public static string FollowedTitle(StringTable strings, int count) =>
            strings.Format(StringKeys.FollowedTitle, ("n", count.ToString(CultureInfo.InvariantCulture)));

        /// <summary>A 32-bit hash of a string and a salt (hashOf in personBio.ts), so each fact of a person is stable and independent.</summary>
        static uint HashOf(string text, int salt)
        {
            unchecked
            {
                var hash = 0x811c9dc5u ^ (uint)salt;
                foreach (var c in text) hash = (hash ^ c) * 0x01000193u;
                return hash;
            }
        }

        static string Number(double value) => value.ToString("F0", CultureInfo.InvariantCulture);

        /// <summary>
        /// A short biography drawn from the id, so it never changes: age and hometown, a hobby, what an
        /// office worker does for a living, how long the person has been here and the trips they made today.
        /// </summary>
        public static List<string> Bio(StringTable strings, BioFacts facts)
        {
            var age = 18 + HashOf(facts.Id, 1) % 60;
            var town = strings.Get("window.person.bio.town." + (HashOf(facts.Id, 2) % TownCount).ToString(CultureInfo.InvariantCulture));
            var hobby = strings.Get("window.person.bio.hobby." + (HashOf(facts.Id, 3) % HobbyCount).ToString(CultureInfo.InvariantCulture));
            var lines = new List<string>
            {
                strings.Format(StringKeys.BioOrigin, ("age", age.ToString(CultureInfo.InvariantCulture)), ("town", town)),
                strings.Format(StringKeys.BioLikes, ("hobby", hobby)),
            };
            if (facts.Kind == "officeWorker")
            {
                var job = strings.Get("window.person.bio.job." + (HashOf(facts.Id, 4) % JobCount).ToString(CultureInfo.InvariantCulture));
                lines.Add(strings.Format(StringKeys.BioJob, ("job", job)));
            }
            var stay = StayText(strings, facts.SinceStep, facts.Step);
            if (stay != null) lines.Add(stay);
            lines.Add(facts.TripsToday == 1
                ? strings.Get(StringKeys.BioTripToday)
                : strings.Format(StringKeys.BioTripsToday, ("n", facts.TripsToday.ToString(CultureInfo.InvariantCulture))));
            return lines;
        }

        static string? StayText(StringTable strings, double? sinceStep, double step)
        {
            if (!sinceStep.HasValue) return null;
            var days = Math.Floor((step - sinceStep.Value) / StepsPerDay);
            if (days < 1) return strings.Get(StringKeys.BioSinceToday);
            if (days < 365) return days == 1 ? strings.Get(StringKeys.BioSinceDay) : strings.Format(StringKeys.BioSinceDays, ("n", Number(days)));
            var years = Math.Floor(days / 365);
            return years == 1 ? strings.Get(StringKeys.BioSinceYear) : strings.Format(StringKeys.BioSinceYears, ("n", Number(years)));
        }

        /// <summary>
        /// The look a portrait draws, as the web's personLook(id, kind, false, 'uniform'): not
        /// carrying, in the work uniform, built as LookTable builds the people shader's entries. A
        /// subject missing from the atlas uses frame 0. Allocates; called when a portrait is baked.
        /// </summary>
        public static PersonLookGpu PortraitLook(string personId, string kind, AtlasCatalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var look = PersonLook.Compute(personId, kind, false, true);
            return LookTable.EntryOf(look, subject =>
            {
                var sprite = catalog.PeopleFrames(subject);
                return sprite.IsNone ? 0u : sprite.Index;
            });
        }
    }
}
