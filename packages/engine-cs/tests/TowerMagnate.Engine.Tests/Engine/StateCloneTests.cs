using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// C# only: TowerState.Clone is written out type by type (StateClone). It must give what a trip
    /// through the save format gives, share nothing with the original, and copy every property.
    /// </summary>
    public class StateCloneTests
    {
        public static IEnumerable<object[]> States()
        {
            foreach (var row in StateFixtures.Names()) yield return new object[] { "fixture " + row[0] };
            foreach (var row in TraceTests.Cases()) yield return new object[] { "trace " + row[0] };
        }

        private static TowerState Load(string source)
        {
            var name = source.Substring(source.IndexOf(' ') + 1);
            return source.StartsWith("fixture ", StringComparison.Ordinal)
                ? Serialization.DeserializeState(StateFixtures.Text(name))
                : Serialization.DeserializeState(TraceFile.Load(name).InitialStateText);
        }

        [Theory(DisplayName = "copies a state to the same hash and JSON as the save format does")]
        [MemberData(nameof(States))]
        public void SameAsSaveFormat(string source)
        {
            var state = Load(source);
            var clone = state.Clone();
            Assert.Equal(Hash.HashState(state), Hash.HashState(clone));
            Assert.Equal(Serialization.SerializeState(state), Serialization.SerializeState(clone));
            Assert.Equal(Serialization.SerializeState(Serialization.CloneState(state)), Serialization.SerializeState(clone));
            AssertDeepCopy(state, clone, "state");
        }

        [Fact(DisplayName = "copies a tower in the middle of a working day, with people on the move")]
        public void SameForARunningTower()
        {
            var state = Serialization.DeserializeState(StateFixtures.Text("state-ten-floor-office"));
            AcceptStars.StepAcceptingStars(state, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay * 1.4));
            var clone = state.Clone();
            Assert.Equal(Hash.HashState(state), Hash.HashState(clone));
            Assert.Equal(Serialization.SerializeState(Serialization.CloneState(state)), Serialization.SerializeState(clone));
            AssertDeepCopy(state, clone, "state");
        }

        [Fact(DisplayName = "leaves the original alone when the copy is changed deep down")]
        public void CopyIsIndependent()
        {
            var state = Serialization.DeserializeState(StateFixtures.Text("state-vertical-slice"));
            AcceptStars.StepAcceptingStars(state, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay * 1.4));
            var hash = Hash.HashState(state);
            var json = Serialization.SerializeState(state);
            var clone = state.Clone();

            clone.People.Level[0] += 1;
            clone.People.Id.Add(999999);
            clone.People.Names.Set("1", "renamed");
            var unit = clone.Units.Values.First();
            unit.Price += 1;
            unit.Name = "changed";
            clone.Units.Set("u-new", new Unit { Id = "u-new" });
            clone.Grid.Levels.Values.First().Structure.Clear();
            var shaft = clone.Shafts.Values.First();
            shaft.Cars[0].Riders.Add("p1");
            shaft.Stops.Add(77);
            clone.TripLedger.Set("424242", new List<double> { 1, 2 });
            foreach (var rows in clone.TripLedger.Values) rows.Add(5);
            clone.Ledger.CurrentWeek.Set("extra", new CategoryTotals { Income = 1 });
            clone.Rng.A += 1;

            Assert.Equal(hash, Hash.HashState(state));
            Assert.Equal(json, Serialization.SerializeState(state));
        }

        [Fact(DisplayName = "keeps a hotel stay rate that was never set out of the copy")]
        public void UnsetStayRateStaysUnset()
        {
            var state = State.CreateTower(1);
            var room = Units.NewUnit("u1", "single-room", 0, 2);
            room.Hotel = new HotelRoom { State = "vacant" };
            state.Units.Set("u1", room);
            var clone = state.Clone();
            Assert.False(clone.Units["u1"].Hotel!.StayRateSpecified);
            room.Hotel.StayRate = null;
            Assert.True(state.Clone().Units["u1"].Hotel!.StayRateSpecified);
            Assert.Equal(Serialization.SerializeState(state), Serialization.SerializeState(state.Clone()));
        }

        /// <summary>
        /// Fills every settable property of every type a tower holds with a value that differs from its
        /// default, then checks the copy has every one of them in new objects. A property added to a
        /// state type and left out of StateClone fails here.
        /// </summary>
        [Fact(DisplayName = "copies every property of every state type")]
        public void CopiesEveryProperty()
        {
            var filler = new Filler();
            var state = (TowerState)filler.Fill(typeof(TowerState), "state");
            AssertDeepCopy(state, state.Clone(), "state");
        }

        private sealed class Filler
        {
            private int _counter;

            private static readonly Dictionary<Type, Type[]> Concrete = new Dictionary<Type, Type[]>
            {
                [typeof(OccupantRef)] = new[] { typeof(UnitOccupant), typeof(TransportOccupant), typeof(ShaftOccupant), typeof(RuinsOccupant) },
                [typeof(ActiveEvent)] = new[] { typeof(Shared.BombThreat), typeof(Shared.Fire) },
            };

            public object Fill(Type type, string path)
            {
                _counter += 1;
                var underlying = Nullable.GetUnderlyingType(type) ?? type;
                if (underlying == typeof(double)) return _counter + 0.25;
                if (underlying == typeof(bool)) return true;
                if (underlying == typeof(uint)) return (uint)_counter;
                if (underlying == typeof(string)) return "s" + _counter;
                if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(List<>))
                {
                    var item = underlying.GetGenericArguments()[0];
                    var list = (IList)Activator.CreateInstance(underlying)!;
                    for (var index = 0; index < 4; index++) list.Add(Fill(Pick(item, index), path + "[" + index + "]"));
                    return list;
                }
                if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(JsRecord<>))
                {
                    var item = underlying.GetGenericArguments()[0];
                    var record = Activator.CreateInstance(underlying)!;
                    var set = underlying.GetMethod("Set")!;
                    var keys = new[] { "k" + _counter, "7", "0", "z" + _counter };
                    for (var index = 0; index < keys.Length; index++) set.Invoke(record, new[] { keys[index], Fill(Pick(item, index), path + "." + keys[index]) });
                    return record;
                }
                if (underlying.IsAbstract)
                {
                    var kind = Pick(underlying, _counter);
                    if (kind == underlying) throw new InvalidOperationException("The filler has no concrete kind for " + type + " at " + path);
                    return Fill(kind, path);
                }
                if (underlying.IsClass)
                {
                    var value = Activator.CreateInstance(underlying)!;
                    foreach (var property in underlying.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (property.SetMethod == null || !property.SetMethod.IsPublic) continue;
                        property.SetValue(value, Fill(property.PropertyType, path + "." + property.Name));
                    }
                    return value;
                }
                throw new InvalidOperationException("The filler has no value for " + type + " at " + path);
            }

            private static Type Pick(Type type, int index) =>
                Concrete.TryGetValue(type, out var kinds) ? kinds[index % kinds.Length] : type;
        }

        /// <summary>Same values everywhere, and no object of the copy is an object of the original.</summary>
        private static void AssertDeepCopy(object? original, object? copy, string path)
        {
            if (original == null || copy == null)
            {
                Assert.True(original == null && copy == null, path + ": one side is null");
                return;
            }
            var type = original.GetType();
            Assert.True(type == copy.GetType(), path + ": " + type.Name + " became " + copy.GetType().Name);
            if (original is double number)
            {
                Assert.True(BitConverter.DoubleToInt64Bits(number) == BitConverter.DoubleToInt64Bits((double)copy), path + ": " + number + " became " + copy);
                return;
            }
            if (type.IsValueType || original is string)
            {
                Assert.True(original.Equals(copy), path + ": " + original + " became " + copy);
                return;
            }
            Assert.False(ReferenceEquals(original, copy), path + " is shared with the original");
            if (original is IList list)
            {
                var other = (IList)copy;
                Assert.True(list.Count == other.Count, path + ": length " + list.Count + " became " + other.Count);
                for (var index = 0; index < list.Count; index++) AssertDeepCopy(list[index], other[index], path + "[" + index + "]");
                return;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(JsRecord<>))
            {
                var entries = type.GetProperty("Entries")!;
                var left = ((IEnumerable)entries.GetValue(original)!).Cast<object>().ToList();
                var right = ((IEnumerable)entries.GetValue(copy)!).Cast<object>().ToList();
                Assert.True(left.Count == right.Count, path + ": " + left.Count + " entries became " + right.Count);
                for (var index = 0; index < left.Count; index++)
                {
                    var pairType = left[index].GetType();
                    var leftKey = (string)pairType.GetProperty("Key")!.GetValue(left[index])!;
                    var rightKey = (string)pairType.GetProperty("Key")!.GetValue(right[index])!;
                    Assert.True(leftKey == rightKey, path + ": key " + leftKey + " became " + rightKey);
                    AssertDeepCopy(pairType.GetProperty("Value")!.GetValue(left[index]), pairType.GetProperty("Value")!.GetValue(right[index]), path + "." + leftKey);
                }
                return;
            }
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;
                AssertDeepCopy(property.GetValue(original), property.GetValue(copy), path + "." + property.Name);
            }
        }
    }
}
