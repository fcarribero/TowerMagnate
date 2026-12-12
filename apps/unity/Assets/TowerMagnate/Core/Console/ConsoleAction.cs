namespace TowerMagnate.Client.Core
{
    /// <summary>What a console line asks the host to do. Parsing only; nothing here runs a command.</summary>
    public abstract class ConsoleAction
    {
        ConsoleAction() { }

        public sealed class Error : ConsoleAction
        {
            public string Message { get; }
            public Error(string message) { Message = message; }
        }

        public sealed class Load : ConsoleAction
        {
            public string Tower { get; }
            public Load(string tower) { Tower = tower; }
        }

        public sealed class NewTower : ConsoleAction
        {
            public uint? Seed { get; }
            public NewTower(uint? seed) { Seed = seed; }
        }

        public sealed class Play : ConsoleAction { }

        public sealed class Login : ConsoleAction
        {
            public string User { get; }
            public string Password { get; }
            public Login(string user, string password) { User = user; Password = password; }
        }

        public sealed class Logout : ConsoleAction { }

        public sealed class Save : ConsoleAction { }

        public sealed class ResetLocal : ConsoleAction { }

        public sealed class Speed : ConsoleAction
        {
            public int Value { get; }
            public Speed(int speed) { Value = speed; }
        }

        public sealed class Step : ConsoleAction
        {
            public int Steps { get; }
            public Step(int steps) { Steps = steps; }
        }

        public sealed class Days : ConsoleAction
        {
            public int Count { get; }
            public Days(int days) { Count = days; }
        }

        public sealed class Goto : ConsoleAction
        {
            public int Level { get; }
            public int? Column { get; }
            public Goto(int level, int? column) { Level = level; Column = column; }
        }

        public sealed class Zoom : ConsoleAction
        {
            public int Value { get; }
            public Zoom(int zoom) { Value = zoom; }
        }

        /// <summary>orbit &lt;yaw&gt; &lt;pitch&gt;: turns the camera to these angles in degrees around the middle of the view (0 0 is straight on).</summary>
        public sealed class Orbit : ConsoleAction
        {
            public float Yaw { get; }
            public float Pitch { get; }
            public Orbit(float yaw, float pitch) { Yaw = yaw; Pitch = pitch; }
        }

        /// <summary>fov &lt;degrees&gt;: the camera's vertical field of view, 6 to 120.</summary>
        public sealed class Fov : ConsoleAction
        {
            public float Degrees { get; }
            public Fov(float degrees) { Degrees = degrees; }
        }

        public sealed class Hour : ConsoleAction
        {
            public double Value { get; }
            public Hour(double hour) { Value = hour; }
        }

        public sealed class Money : ConsoleAction
        {
            public bool Infinite { get; }
            public Money(bool infinite) { Infinite = infinite; }
        }

        public sealed class Cmd : ConsoleAction
        {
            public string Json { get; }
            /// <summary>The line is meant to be refused (<c>refused unit office 200 80</c>): a refusal finishes it, an acceptance fails it.</summary>
            public bool ExpectRefusal { get; }
            public Cmd(string json, bool expectRefusal = false)
            {
                Json = json;
                ExpectRefusal = expectRefusal;
            }
        }

        public sealed class Weather : ConsoleAction
        {
            public string Kind { get; }
            public Weather(string kind) { Kind = kind; }
        }

        public sealed class Shot : ConsoleAction
        {
            public string? Name { get; }
            public Shot(string? name) { Name = name; }
        }

        public sealed class Hash : ConsoleAction { }

        /// <summary>A one-off event effect that began ElapsedMs ago: a blast over level's columns X0 to X1, the helicopter or Santa.</summary>
        public sealed class Effect : ConsoleAction
        {
            public TransientKind Kind { get; }
            public int Level { get; }
            public int X0 { get; }
            public int X1 { get; }
            public int ElapsedMs { get; }

            public Effect(TransientKind kind, int level, int x0, int x1, int elapsedMs)
            {
                Kind = kind;
                Level = level;
                X0 = x0;
                X1 = x1;
                ElapsedMs = elapsedMs;
            }
        }

        /// <summary>The sun's intensity (SceneLighting), for shots of the lit and the unlit art.</summary>
        public sealed class Light : ConsoleAction
        {
            public float Intensity { get; }
            public Light(float intensity) { Intensity = intensity; }
        }

        /// <summary>A dev overlay: heat (noise), dirt, checker (the hotel overlay's unit checker) or off.</summary>
        public sealed class Overlay : ConsoleAction
        {
            public string Kind { get; }
            public Overlay(string kind) { Kind = kind; }
        }

        /// <summary>The depth of field mode: gaussian, bokeh or off (PostSetup.Mode).</summary>
        public sealed class Dof : ConsoleAction
        {
            public string Mode { get; }
            public Dof(string mode) { Mode = mode; }
        }

        /// <summary>Post-processing on or off on the camera, for the cost of post (PostSetup.PostProcessing).</summary>
        public sealed class Post : ConsoleAction
        {
            public bool On { get; }
            public Post(bool on) { On = on; }
        }

        /// <summary>event bomb|fire: opens a bomb threat or a fire now, as the daily roll would (dev towers only).</summary>
        public sealed class Event : ConsoleAction
        {
            public string Kind { get; }
            public Event(string kind) { Kind = kind; }
        }

        /// <summary>marks on|off: the person marks' draw on or off.</summary>
        public sealed class Marks : ConsoleAction
        {
            public bool On { get; }
            public Marks(bool on) { On = on; }
        }
    }
}
