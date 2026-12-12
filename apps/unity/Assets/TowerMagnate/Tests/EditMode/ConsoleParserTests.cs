using Newtonsoft.Json;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ConsoleParserTests
    {
        static T Parse<T>(string line) where T : ConsoleAction
        {
            var action = ConsoleParser.Parse(line);
            if (action is ConsoleAction.Error error) Assert.Fail("error: " + error.Message);
            Assert.IsInstanceOf<T>(action);
            return (T)action;
        }

        static void AssertError(string line) => Assert.IsInstanceOf<ConsoleAction.Error>(ConsoleParser.Parse(line));

        static T RoundTrip<T>(string line) where T : Command
        {
            var cmd = Parse<ConsoleAction.Cmd>(line);
            var command = JsonConvert.DeserializeObject<Command>(cmd.Json);
            Assert.IsInstanceOf<T>(command);
            return (T)command!;
        }

        [Test]
        public void LoadTakesADevTowerName()
        {
            Assert.AreEqual("hundred-floor", Parse<ConsoleAction.Load>("load hundred-floor").Tower);
            Assert.AreEqual("full-15k", Parse<ConsoleAction.Load>("load full-15k").Tower);
        }

        [Test]
        public void UnknownDevTowerIsAnError() => AssertError("load nowhere");

        [Test]
        public void NewTakesAnOptionalSeed()
        {
            Assert.IsNull(Parse<ConsoleAction.NewTower>("new").Seed);
            Assert.AreEqual(42u, Parse<ConsoleAction.NewTower>("new 42").Seed);
            AssertError("new -1");
        }

        [Test]
        public void PlayLogoutSaveResetLocalAndHashTakeNoArguments()
        {
            Parse<ConsoleAction.Play>("play");
            Parse<ConsoleAction.Logout>("logout");
            Parse<ConsoleAction.Save>("save");
            Parse<ConsoleAction.ResetLocal>("reset-local");
            Parse<ConsoleAction.Hash>("hash");
            AssertError("play now");
        }

        [Test]
        public void LoginTakesUserAndPassword()
        {
            var login = Parse<ConsoleAction.Login>("login ana secret");
            Assert.AreEqual("ana", login.User);
            Assert.AreEqual("secret", login.Password);
        }

        [Test]
        public void SpeedTakesZeroToFour() => Assert.AreEqual(4, Parse<ConsoleAction.Speed>("speed 4").Value);

        [Test]
        public void SpeedOutOfRangeIsAnError()
        {
            AssertError("speed 5");
            AssertError("speed -1");
            AssertError("speed fast");
        }

        [Test]
        public void StepAndDaysTakeACount()
        {
            Assert.AreEqual(100, Parse<ConsoleAction.Step>("step 100").Steps);
            Assert.AreEqual(3, Parse<ConsoleAction.Days>("days 3").Count);
            AssertError("step 0");
        }

        [Test]
        public void GotoTakesALevelAndAnOptionalColumn()
        {
            var level = Parse<ConsoleAction.Goto>("goto -1");
            Assert.AreEqual(-1, level.Level);
            Assert.IsNull(level.Column);
            var both = Parse<ConsoleAction.Goto>("goto 12 340");
            Assert.AreEqual(12, both.Level);
            Assert.AreEqual(340, both.Column);
            AssertError("goto 0");
            AssertError("goto -11");
            AssertError("goto 105");
            AssertError("goto 5 -1");
            AssertError("goto 5 375");
        }

        [Test]
        public void ZoomTakesOneToFour()
        {
            Assert.AreEqual(4, Parse<ConsoleAction.Zoom>("zoom 4").Value);
            AssertError("zoom 0");
            AssertError("zoom 5");
        }

        [Test]
        public void HourAcceptsDecimals()
        {
            Assert.AreEqual(7.5, Parse<ConsoleAction.Hour>("hour 7.5").Value);
            Assert.AreEqual(0.0, Parse<ConsoleAction.Hour>("hour 0").Value);
            AssertError("hour 24");
            AssertError("hour -0.5");
        }

        [Test]
        public void MoneyTakesInfOrOff()
        {
            Assert.IsTrue(Parse<ConsoleAction.Money>("money inf").Infinite);
            Assert.IsFalse(Parse<ConsoleAction.Money>("money off").Infinite);
            AssertError("money lots");
        }

        [Test]
        public void CmdKeepsTheJsonAsTyped()
        {
            const string json = "{\"type\":\"buildFloor\",\"level\":2,\"x0\":10,\"x1\":40}";
            Assert.AreEqual(json, Parse<ConsoleAction.Cmd>("cmd " + json).Json);
        }

        [Test]
        public void RefusedWrapsACommandLineThatShouldBeRefused()
        {
            var refused = Parse<ConsoleAction.Cmd>("refused unit office 200 80");
            Assert.IsTrue(refused.ExpectRefusal);
            Assert.AreEqual(Parse<ConsoleAction.Cmd>("unit office 200 80").Json, refused.Json);
            Assert.IsFalse(Parse<ConsoleAction.Cmd>("unit office 200 80").ExpectRefusal);
            AssertError("refused");
            AssertError("refused speed 2");
            AssertError("refused unit office");
        }

        [Test]
        public void FloorShortcutExpandsToBuildFloorJson()
        {
            Assert.AreEqual("{\"type\":\"buildFloor\",\"level\":2,\"x0\":10,\"x1\":40}",
                Parse<ConsoleAction.Cmd>("floor 2 10 40").Json);
            var floor = RoundTrip<BuildFloorCommand>("floor 2 10 40");
            Assert.AreEqual(2, floor.Level);
            Assert.AreEqual(10, floor.X0);
            Assert.AreEqual(40, floor.X1);
        }

        [Test]
        public void UnitShortcutExpandsToBuildUnitJson()
        {
            Assert.AreEqual("{\"type\":\"buildUnit\",\"unitType\":\"office\",\"x\":12,\"level\":3}",
                Parse<ConsoleAction.Cmd>("unit office 12 3").Json);
            var unit = RoundTrip<BuildUnitCommand>("unit office 12 3");
            Assert.AreEqual("office", unit.UnitType);
            Assert.AreEqual(12, unit.X);
            Assert.AreEqual(3, unit.Level);
        }

        [Test]
        public void ShaftShortcutExpandsToBuildShaftJson()
        {
            Assert.AreEqual("{\"type\":\"buildShaft\",\"shaftType\":\"standard\",\"x\":5,\"bottom\":1,\"top\":9}",
                Parse<ConsoleAction.Cmd>("shaft standard 5 1 9").Json);
            var shaft = RoundTrip<BuildShaftCommand>("shaft standard 5 1 9");
            Assert.AreEqual("standard", shaft.ShaftType);
            Assert.AreEqual(9, shaft.Top);
        }

        [Test]
        public void CarShortcutExpandsToAddCarJson()
        {
            Assert.AreEqual("{\"type\":\"addCar\",\"shaftId\":\"s1\"}", Parse<ConsoleAction.Cmd>("car s1").Json);
            Assert.AreEqual("s1", RoundTrip<AddCarCommand>("car s1").ShaftId);
        }

        [Test]
        public void StairsShortcutExpandsToBuildTransportJson()
        {
            Assert.AreEqual("{\"type\":\"buildTransport\",\"transportType\":\"stairs\",\"x\":7,\"level\":2}",
                Parse<ConsoleAction.Cmd>("stairs 7 2").Json);
            Assert.AreEqual("stairs", RoundTrip<BuildTransportCommand>("stairs 7 2").TransportType);
        }

        [Test]
        public void DemolishPicksTheTargetKindFromTheIdPrefix()
        {
            Assert.IsInstanceOf<DemolishUnit>(RoundTrip<DemolishCommand>("demolish u12").Target);
            Assert.IsInstanceOf<DemolishTransport>(RoundTrip<DemolishCommand>("demolish t3").Target);
            Assert.IsInstanceOf<DemolishShaft>(RoundTrip<DemolishCommand>("demolish s4").Target);
            Assert.AreEqual("{\"type\":\"demolish\",\"target\":{\"kind\":\"unit\",\"id\":\"u12\"}}",
                Parse<ConsoleAction.Cmd>("demolish u12").Json);
            AssertError("demolish x9");
        }

        [Test]
        public void WeatherTakesAKnownKind()
        {
            Assert.AreEqual("rain", Parse<ConsoleAction.Weather>("weather rain").Kind);
            AssertError("weather snow");
        }

        [Test]
        public void WeatherAutoReturnsToTheFramesWeather()
        {
            Assert.AreEqual("auto", Parse<ConsoleAction.Weather>("weather auto").Kind);
            Assert.AreEqual("auto", Parse<ConsoleAction.Weather>("weather AUTO").Kind);
            AssertError("weather auto now");
        }

        [Test]
        public void ShotTakesAnOptionalName()
        {
            Assert.IsNull(Parse<ConsoleAction.Shot>("shot").Name);
            Assert.AreEqual("lobby", Parse<ConsoleAction.Shot>("shot lobby").Name);
        }

        [Test]
        public void OverlayTakesHeatDirtCheckerOrOff()
        {
            foreach (var kind in new[] { "heat", "dirt", "checker", "off" })
            {
                Assert.AreEqual(kind, Parse<ConsoleAction.Overlay>("overlay " + kind).Kind);
            }
            Assert.AreEqual("dirt", Parse<ConsoleAction.Overlay>("overlay DIRT").Kind);
        }

        [Test]
        public void EffectTakesAKindAndHowLongAgoItBegan()
        {
            var helicopter = Parse<ConsoleAction.Effect>("effect helicopter 3000");
            Assert.AreEqual(TransientKind.Helicopter, helicopter.Kind);
            Assert.AreEqual(3000, helicopter.ElapsedMs);
            Assert.AreEqual(0, Parse<ConsoleAction.Effect>("effect santa").ElapsedMs);
            var blast = Parse<ConsoleAction.Effect>("effect blast 11 120 135 100");
            Assert.AreEqual(TransientKind.Blast, blast.Kind);
            Assert.AreEqual((11, 120, 135, 100), (blast.Level, blast.X0, blast.X1, blast.ElapsedMs));
            AssertError("effect");
            AssertError("effect fireworks");
            AssertError("effect blast 11 120");
            AssertError("effect blast 11 135 120");
            AssertError("effect helicopter -5");
        }

        [Test]
        public void LightTakesAnIntensityFromZeroToFour()
        {
            Assert.AreEqual(0.2f, Parse<ConsoleAction.Light>("light 0.2").Intensity);
            AssertError("light");
            AssertError("light -1");
            AssertError("light 5");
            AssertError("light dim");
        }

        [Test]
        public void DofTakesGaussianBokehOrOff()
        {
            foreach (var mode in new[] { "gaussian", "bokeh", "off" })
            {
                Assert.AreEqual(mode, Parse<ConsoleAction.Dof>("dof " + mode).Mode);
            }
            Assert.AreEqual("bokeh", Parse<ConsoleAction.Dof>("dof BOKEH").Mode);
            AssertError("dof");
            AssertError("dof tilt");
            AssertError("dof gaussian bokeh");
        }

        [Test]
        public void PostTakesOnOrOff()
        {
            Assert.IsTrue(Parse<ConsoleAction.Post>("post on").On);
            Assert.IsFalse(Parse<ConsoleAction.Post>("post off").On);
            Assert.IsFalse(Parse<ConsoleAction.Post>("post OFF").On);
            AssertError("post");
            AssertError("post maybe");
            AssertError("post on off");
        }

        [Test]
        public void MarksTakesOnOrOff()
        {
            Assert.IsTrue(Parse<ConsoleAction.Marks>("marks on").On);
            Assert.IsFalse(Parse<ConsoleAction.Marks>("marks OFF").On);
            AssertError("marks");
            AssertError("marks maybe");
        }

        [Test]
        public void EventTakesBombOrFire()
        {
            Assert.AreEqual("bomb", Parse<ConsoleAction.Event>("event bomb").Kind);
            Assert.AreEqual("fire", Parse<ConsoleAction.Event>("event FIRE").Kind);
            AssertError("event");
            AssertError("event flood");
            AssertError("event bomb fire");
        }

        [Test]
        public void UnknownOverlayIsAnError()
        {
            AssertError("overlay smoke");
            AssertError("overlay");
            AssertError("overlay heat dirt");
        }

        [Test]
        public void UnknownCommandIsAnError() => AssertError("dance");

        [Test]
        public void MissingArgumentIsAnError()
        {
            AssertError("load");
            AssertError("login ana");
            AssertError("floor 2 10");
            AssertError("cmd");
            AssertError("");
        }

        [Test]
        public void ShortcutWordsCannotInjectJson()
        {
            AssertError("car s1\",\"x");
            AssertError("unit of\"fice 1 1");
        }

        [Test]
        public void StepAndDaysAreCapped()
        {
            Assert.AreEqual(1000000, Parse<ConsoleAction.Step>("step 1000000").Steps);
            AssertError("step 1000001");
            Assert.AreEqual(365, Parse<ConsoleAction.Days>("days 365").Count);
            AssertError("days 366");
        }
    }
}
