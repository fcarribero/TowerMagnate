using System;
using System.Globalization;

namespace TowerMagnate.Client.Core
{
    /// <summary>Turns a dev console line into a <see cref="ConsoleAction"/>. Never throws.</summary>
    public static class ConsoleParser
    {
        static readonly string[] DevTowers =
        {
            "hundred-floor", "vertical-slice", "ten-floor-office", "every-unit",
            "event-showcase", "vip-wedding", "bomb-search", "full-15k",
        };

        static readonly string[] WeatherKinds = { "sunny", "cloudy", "rain", "auto" };

        static readonly string[] OverlayKinds = { "heat", "dirt", "checker", "off" };

        static readonly string[] DofModes = { "gaussian", "bokeh", "off" };

        static readonly char[] Blanks = { ' ', '\t' };

        /// <summary>The most steps one `step` line runs.</summary>
        public const int MaxSteps = 1000000;

        /// <summary>The most days one `days` line runs.</summary>
        public const int MaxDays = 365;

        public static ConsoleAction Parse(string line)
        {
            var text = (line ?? "").Trim();
            if (text.Length == 0) return Fail("empty line");

            var split = text.IndexOfAny(Blanks);
            var word = (split < 0 ? text : text.Substring(0, split)).ToLowerInvariant();
            var rest = split < 0 ? "" : text.Substring(split + 1).Trim();
            var args = rest.Length == 0 ? new string[0] : rest.Split(Blanks, StringSplitOptions.RemoveEmptyEntries);

            switch (word)
            {
                case "load": return Load(args);
                case "new": return NewTower(args);
                case "play": return NoArgs(args, word, new ConsoleAction.Play());
                case "login": return Login(args);
                case "logout": return NoArgs(args, word, new ConsoleAction.Logout());
                case "save": return NoArgs(args, word, new ConsoleAction.Save());
                case "reset-local": return NoArgs(args, word, new ConsoleAction.ResetLocal());
                case "hash": return NoArgs(args, word, new ConsoleAction.Hash());
                case "speed": return Speed(args);
                case "step": return Positive(args, word, MaxSteps, n => new ConsoleAction.Step(n));
                case "days": return Positive(args, word, MaxDays, n => new ConsoleAction.Days(n));
                case "goto": return Goto(args);
                case "zoom": return Zoom(args);
                case "orbit": return Orbit(args);
                case "fov": return Fov(args);
                case "hour": return Hour(args);
                case "money": return Money(args);
                case "cmd": return rest.Length == 0 ? Fail("cmd needs a JSON command") : new ConsoleAction.Cmd(rest);
                case "refused": return Refused(rest);
                case "weather": return Weather(args);
                case "overlay": return Overlay(args);
                case "effect": return Effect(args);
                case "event": return Event(args);
                case "light": return Light(args);
                case "dof": return Dof(args);
                case "post": return Post(args);
                case "marks": return Marks(args);
                case "shot": return Shot(args);
                case "floor": return Floor(args);
                case "unit": return Unit(args);
                case "shaft": return Shaft(args);
                case "car": return Car(args);
                case "stairs": return Stairs(args);
                case "demolish": return Demolish(args);
                default: return Fail("unknown command: " + word);
            }
        }

        static ConsoleAction Fail(string message) => new ConsoleAction.Error(message);

        static ConsoleAction NoArgs(string[] args, string word, ConsoleAction action) =>
            args.Length == 0 ? action : Fail(word + " takes no arguments");

        static ConsoleAction Usage(string usage) => Fail("usage: " + usage);

        static bool TryInt(string s, out int value) =>
            int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

        /// <summary>An integer as JSON writes it, whatever the current culture.</summary>
        static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        // Words that end up inside generated JSON stay plain so they cannot break out of a string.
        static bool IsWord(string s)
        {
            if (s.Length == 0) return false;
            foreach (var c in s)
            {
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '-' && c != '_')
                    return false;
            }
            return true;
        }

        static ConsoleAction Load(string[] args)
        {
            if (args.Length != 1) return Usage("load <tower>");
            return Array.IndexOf(DevTowers, args[0]) >= 0
                ? new ConsoleAction.Load(args[0])
                : Fail("unknown dev tower: " + args[0]);
        }

        static ConsoleAction NewTower(string[] args)
        {
            if (args.Length == 0) return new ConsoleAction.NewTower(null);
            if (args.Length > 1) return Usage("new [seed]");
            return uint.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var seed)
                ? new ConsoleAction.NewTower(seed)
                : Fail("seed must be a non-negative integer: " + args[0]);
        }

        static ConsoleAction Login(string[] args) =>
            args.Length == 2 ? new ConsoleAction.Login(args[0], args[1]) : Usage("login <user> <password>");

        static ConsoleAction Speed(string[] args)
        {
            if (args.Length != 1 || !TryInt(args[0], out var speed)) return Usage("speed <0-4>");
            return speed >= 0 && speed <= 4 ? new ConsoleAction.Speed(speed) : Fail("speed must be 0 to 4");
        }

        static ConsoleAction Positive(string[] args, string word, int max, Func<int, ConsoleAction> make)
        {
            if (args.Length != 1 || !TryInt(args[0], out var n)) return Usage(word + " <count>");
            if (n <= 0) return Fail(word + " needs a count above 0");
            return n <= max ? make(n) : Fail(word + " takes at most " + N(max));
        }

        static ConsoleAction Goto(string[] args)
        {
            if (args.Length < 1 || args.Length > 2 || !TryInt(args[0], out var level)) return Usage("goto <level> [column]");
            // There is no level 0: level -1 sits directly under level 1.
            if (level == 0 || level < WorldMap.LowestLevel || level > WorldMap.HighestLevel)
                return Fail("level must be " + WorldMap.LowestLevel + " to -1 or 1 to " + WorldMap.HighestLevel);
            if (args.Length == 1) return new ConsoleAction.Goto(level, null);
            if (!TryInt(args[1], out var column)) return Fail("column must be an integer: " + args[1]);
            return column >= 0 && column < WorldMap.Columns
                ? new ConsoleAction.Goto(level, column)
                : Fail("column must be 0 to " + (WorldMap.Columns - 1));
        }

        static ConsoleAction Zoom(string[] args)
        {
            if (args.Length != 1 || !TryInt(args[0], out var zoom)) return Usage("zoom <1-4>");
            return zoom >= 1 && zoom <= 4 ? new ConsoleAction.Zoom(zoom) : Fail("zoom must be 1 to 4");
        }

        static ConsoleAction Orbit(string[] args)
        {
            if (args.Length != 2 || !TryAngle(args[0], out var yaw) || !TryAngle(args[1], out var pitch)) return Usage("orbit <yaw> <pitch>");
            return Math.Abs(yaw) <= 89 && Math.Abs(pitch) <= 89 ? new ConsoleAction.Orbit((float)yaw, (float)pitch) : Fail("yaw and pitch must be -89 to 89");
        }

        static ConsoleAction Fov(string[] args)
        {
            if (args.Length != 1 || !TryAngle(args[0], out var degrees)) return Usage("fov <6-120>");
            return degrees >= 6 && degrees <= 120 ? new ConsoleAction.Fov((float)degrees) : Fail("fov must be 6 to 120");
        }

        static bool TryAngle(string text, out double degrees) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out degrees) && !double.IsNaN(degrees) && !double.IsInfinity(degrees);

        static ConsoleAction Hour(string[] args)
        {
            if (args.Length != 1 ||
                !double.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var hour) ||
                double.IsNaN(hour))
                return Usage("hour <0-24)");
            return hour >= 0 && hour < 24 ? new ConsoleAction.Hour(hour) : Fail("hour must be at least 0 and below 24");
        }

        static ConsoleAction Money(string[] args)
        {
            if (args.Length == 1 && args[0] == "inf") return new ConsoleAction.Money(true);
            if (args.Length == 1 && args[0] == "off") return new ConsoleAction.Money(false);
            return Usage("money inf|off");
        }

        static ConsoleAction Weather(string[] args)
        {
            if (args.Length != 1) return Usage("weather sunny|cloudy|rain|auto");
            var kind = args[0].ToLowerInvariant();
            return Array.IndexOf(WeatherKinds, kind) >= 0 ? new ConsoleAction.Weather(kind) : Fail("unknown weather: " + args[0]);
        }

        static ConsoleAction Overlay(string[] args)
        {
            if (args.Length != 1) return Usage("overlay heat|dirt|checker|off");
            var kind = args[0].ToLowerInvariant();
            return Array.IndexOf(OverlayKinds, kind) >= 0 ? new ConsoleAction.Overlay(kind) : Fail("unknown overlay: " + args[0]);
        }

        static ConsoleAction Dof(string[] args)
        {
            if (args.Length != 1) return Usage("dof gaussian|bokeh|off");
            var mode = args[0].ToLowerInvariant();
            return Array.IndexOf(DofModes, mode) >= 0 ? new ConsoleAction.Dof(mode) : Fail("unknown depth of field mode: " + args[0]);
        }

        static ConsoleAction Post(string[] args)
        {
            var value = args.Length == 1 ? args[0].ToLowerInvariant() : "";
            if (value == "on") return new ConsoleAction.Post(true);
            if (value == "off") return new ConsoleAction.Post(false);
            return Usage("post on|off");
        }

        /// <summary>marks on|off: draws the person marks (PersonMarkRenderer) or not, to measure their cost.</summary>
        static ConsoleAction Marks(string[] args)
        {
            var value = args.Length == 1 ? args[0].ToLowerInvariant() : "";
            if (value == "on") return new ConsoleAction.Marks(true);
            if (value == "off") return new ConsoleAction.Marks(false);
            return Usage("marks on|off");
        }

        /// <summary>effect helicopter|santa [ms] or effect blast &lt;level&gt; &lt;x0&gt; &lt;x1&gt; [ms]: a one-off effect that began ms ago.</summary>
        static ConsoleAction Effect(string[] args)
        {
            const string usage = "effect helicopter|santa [ms] | effect blast <level> <x0> <x1> [ms]";
            if (args.Length == 0) return Usage(usage);
            var kind = args[0].ToLowerInvariant();
            int elapsed = 0;
            if (kind == "helicopter" || kind == "santa")
            {
                if (args.Length > 2 || (args.Length == 2 && (!TryInt(args[1], out elapsed) || elapsed < 0))) return Usage(usage);
                return new ConsoleAction.Effect(kind == "santa" ? TransientKind.Santa : TransientKind.Helicopter, 0, 0, 0, elapsed);
            }
            if (kind != "blast" || args.Length < 4 || args.Length > 5) return Usage(usage);
            if (!TryInt(args[1], out var level) || !TryInt(args[2], out var x0) || !TryInt(args[3], out var x1) || x1 < x0) return Usage(usage);
            if (args.Length == 5 && (!TryInt(args[4], out elapsed) || elapsed < 0)) return Usage(usage);
            return new ConsoleAction.Effect(TransientKind.Blast, level, x0, x1, elapsed);
        }

        /// <summary>event bomb|fire: opens a bomb threat or a fire now, as the daily roll would (DevRequest.OpenEvent, dev towers only).</summary>
        static ConsoleAction Event(string[] args)
        {
            if (args.Length != 1) return Usage("event bomb|fire");
            var kind = args[0].ToLowerInvariant();
            return kind == "bomb" || kind == "fire" ? new ConsoleAction.Event(kind) : Fail("unknown event: " + args[0]);
        }

        /// <summary>light &lt;intensity&gt;: the sun's intensity, 0 to 4, instead of the sky key's, until a shot starts (SceneLighting.IntensityOverride).</summary>
        static ConsoleAction Light(string[] args)
        {
            if (args.Length != 1 || !double.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var intensity) || !(intensity >= 0 && intensity <= 4))
                return Usage("light <intensity 0 to 4>");
            return new ConsoleAction.Light((float)intensity);
        }

        static ConsoleAction Shot(string[] args)
        {
            if (args.Length == 0) return new ConsoleAction.Shot(null);
            if (args.Length == 1) return new ConsoleAction.Shot(args[0]);
            return Usage("shot [name]");
        }

        static ConsoleAction Floor(string[] args)
        {
            if (args.Length != 3 || !TryInt(args[0], out var level) || !TryInt(args[1], out var x0) || !TryInt(args[2], out var x1))
                return Usage("floor <level> <x0> <x1>");
            return Json("{\"type\":\"buildFloor\",\"level\":" + N(level) + ",\"x0\":" + N(x0) + ",\"x1\":" + N(x1) + "}");
        }

        /// <summary>A command line that the engine should refuse, such as a shot's refused build for the toast.</summary>
        static ConsoleAction Refused(string rest)
        {
            if (rest.Length == 0) return Usage("refused <command line>");
            var inner = Parse(rest);
            if (inner is ConsoleAction.Cmd cmd) return new ConsoleAction.Cmd(cmd.Json, true);
            return inner is ConsoleAction.Error ? inner : Fail("refused takes a command line, such as unit, floor or cmd");
        }

        static ConsoleAction Unit(string[] args)
        {
            if (args.Length != 3 || !IsWord(args[0]) || !TryInt(args[1], out var x) || !TryInt(args[2], out var level))
                return Usage("unit <type> <column> <level>");
            return Json("{\"type\":\"buildUnit\",\"unitType\":\"" + args[0] + "\",\"x\":" + N(x) + ",\"level\":" + N(level) + "}");
        }

        static ConsoleAction Shaft(string[] args)
        {
            if (args.Length != 4 || !IsWord(args[0]) || !TryInt(args[1], out var x) || !TryInt(args[2], out var bottom) || !TryInt(args[3], out var top))
                return Usage("shaft <type> <column> <bottom> <top>");
            return Json("{\"type\":\"buildShaft\",\"shaftType\":\"" + args[0] + "\",\"x\":" + N(x) + ",\"bottom\":" + N(bottom) + ",\"top\":" + N(top) + "}");
        }

        static ConsoleAction Car(string[] args)
        {
            if (args.Length != 1 || !IsWord(args[0])) return Usage("car <shaft>");
            return Json("{\"type\":\"addCar\",\"shaftId\":\"" + args[0] + "\"}");
        }

        static ConsoleAction Stairs(string[] args)
        {
            if (args.Length != 2 || !TryInt(args[0], out var x) || !TryInt(args[1], out var level))
                return Usage("stairs <column> <level>");
            return Json("{\"type\":\"buildTransport\",\"transportType\":\"stairs\",\"x\":" + N(x) + ",\"level\":" + N(level) + "}");
        }

        static ConsoleAction Demolish(string[] args)
        {
            if (args.Length != 1 || !IsWord(args[0])) return Usage("demolish <id>");
            var id = args[0];
            string kind;
            switch (id[0])
            {
                case 'u': kind = "unit"; break;
                case 't': kind = "transport"; break;
                case 's': kind = "shaft"; break;
                default: return Fail("id must start with u, t or s: " + id);
            }
            return Json("{\"type\":\"demolish\",\"target\":{\"kind\":\"" + kind + "\",\"id\":\"" + id + "\"}}");
        }

        static ConsoleAction Json(string json) => new ConsoleAction.Cmd(json);
    }
}
