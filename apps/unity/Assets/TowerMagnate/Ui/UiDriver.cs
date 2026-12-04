using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Puts the UI in the state a shot's <c>ui</c> object asks for. Each part of the UI registers a
    /// handler for the fields it draws; registering again replaces the earlier handler (pointer listeners add up instead). A field
    /// with a value other than its default that nothing handles is an error, so a shot never
    /// silently shows less than it asks for.
    /// </summary>
    public sealed class UiDriver
    {
        readonly Func<RenderFrame?> frame;
        readonly Action<float> setSize;
        readonly Action reset;
        readonly Dictionary<string, Action> screens = new Dictionary<string, Action>(StringComparer.Ordinal);
        readonly Dictionary<string, Action> dialogs = new Dictionary<string, Action>(StringComparer.Ordinal);
        readonly Dictionary<string, Action<string?, string?>> opens = new Dictionary<string, Action<string?, string?>>(StringComparer.Ordinal);
        readonly Dictionary<string, Action> resets = new Dictionary<string, Action>(StringComparer.Ordinal);
        Action<string, string?>? tool;
        Action<string>? overlay;
        Action<float, float>? pointer;
        Action<float, float, float, float>? drag;
        Action<float, float>? click;
        readonly List<Func<bool>> settles = new List<Func<bool>>();
        Action<IReadOnlyList<string>>? notices;

        /// <param name="frame">The newest frame, for <c>auto</c> targets.</param>
        /// <param name="setSize">Sets the size setting.</param>
        /// <param name="reset">Undoes what an earlier Apply forced that the handlers do not set again.</param>
        internal UiDriver(Func<RenderFrame?> frame, Action<float> setSize, Action reset)
        {
            this.frame = frame;
            this.setSize = setSize;
            this.reset = reset;
        }

        public void OnScreen(string id, Action show) => screens[id] = show;

        /// <summary>
        /// Something Apply undoes before it sets the next spec, such as an open Menú or the gallery
        /// screen, so a shot shows only what it asks for. Registering the same id again replaces it.
        /// </summary>
        public void OnReset(string id, Action undo) => resets[id] = undo;

        /// <summary>
        /// The handler of open tokens with this prefix. A token splits at ':' into prefix, target and
        /// rest; the handler gets the target and the rest (<c>shaft:auto:cars</c> gives the first
        /// shaft's id and <c>cars</c>).
        /// </summary>
        public void OnOpen(string prefix, Action<string?, string?> open) => opens[prefix] = open;

        public void OnDialog(string id, Action show) => dialogs[id] = show;

        /// <summary>The handler of the tool and the category tab (null for the tool's own).</summary>
        public void OnTool(Action<string, string?> pick) => tool = pick;

        public void OnOverlay(Action<string> pick) => overlay = pick;

        /// <summary>
        /// A listener of the shot's pointer, a world point (x, y) on the tower front. Unlike the other
        /// handlers, listeners add up: the ruler and the tools each follow the same pointer.
        /// </summary>
        public void OnPointer(Action<float, float> at) => pointer += at;

        public void OnDrag(Action<float, float, float, float> drag) => this.drag = drag;

        /// <summary>The handler of a click at the shot's pointer, a world point.</summary>
        public void OnClick(Action<float, float> click) => this.click = click;

        /// <summary>
        /// A check the shot waits on after Apply, such as a window whose slot the host has not built
        /// yet; every check must hold before the capture. Checks add up.
        /// </summary>
        public void OnSettle(Func<bool> settled) => settles.Add(settled);

        /// <summary>True when every settle check holds: what Apply asked for has had its data.</summary>
        public bool Settled
        {
            get
            {
                foreach (var settled in settles)
                {
                    if (!settled()) return false;
                }
                return true;
            }
        }

        public void OnNotices(Action<IReadOnlyList<string>> push) => notices = push;

        /// <summary>
        /// Applies a spec: size, screen, overlay, tool, pointer, drag, click, windows, dialog, notices. Every
        /// field is checked before any handler runs; one that nothing handles throws ArgumentException
        /// naming the field and the value.
        /// </summary>
        public void Apply(UiShotSpec spec)
        {
            var problem = spec.Problem();
            if (problem != null) throw new ArgumentException(problem, nameof(spec));

            if (!screens.ContainsKey(spec.Screen) && spec.Screen != UiShotSpec.DefaultScreen) throw Unhandled("screen", spec.Screen);
            if (overlay == null && spec.Overlay != UiShotSpec.DefaultOverlay) throw Unhandled("overlay", spec.Overlay);
            if (tool == null && (spec.Tool != UiShotSpec.DefaultTool || spec.Category != null)) throw Unhandled("tool", spec.Tool + (spec.Category != null ? " in " + spec.Category : ""));
            if (pointer == null && spec.Pointer != null) throw Unhandled("pointer", Point(spec.Pointer));
            if (drag == null && spec.Drag != null) throw Unhandled("drag", Point(spec.Drag[0]) + " to " + Point(spec.Drag[1]));
            if (click == null && spec.Click) throw Unhandled("click", "true");
            var windows = new List<(Action<string?, string?> Open, string? Target, string? Remainder)>(spec.Open.Count);
            foreach (var token in spec.Open)
            {
                var (prefix, target, rest) = Split(token);
                if (!opens.TryGetValue(prefix, out var open)) throw Unhandled("open", token);
                if (target == "auto") target = Resolve(prefix, token);
                windows.Add((open, target, rest));
            }
            Action? dialog = null;
            if (spec.Dialog != null && !dialogs.TryGetValue(spec.Dialog, out dialog)) throw Unhandled("dialog", spec.Dialog);
            if (notices == null && spec.Notices.Count > 0) throw Unhandled("notices", string.Join(", ", spec.Notices));

            reset();
            foreach (var undo in resets.Values) undo();
            setSize(spec.Size);
            if (screens.TryGetValue(spec.Screen, out var screen)) screen();
            overlay?.Invoke(spec.Overlay);
            tool?.Invoke(spec.Tool, spec.Category);
            if (spec.Pointer != null) pointer!(spec.Pointer[0], spec.Pointer[1]);
            if (spec.Drag != null) drag!(spec.Drag[0][0], spec.Drag[0][1], spec.Drag[1][0], spec.Drag[1][1]);
            if (spec.Click) click!(spec.Pointer![0], spec.Pointer[1]);
            foreach (var window in windows) window.Open(window.Target, window.Remainder);
            dialog?.Invoke();
            if (spec.Notices.Count > 0) notices!(spec.Notices);
        }

        /// <summary>
        /// The parameters a shot's notice is shown with: those of the first entry for its key in the
        /// notices fixture (packages/engine-cs/fixtures/client/notices.json); a key that is not
        /// listed has none.
        /// </summary>
        internal static NoticeParams SampleParams(string key)
        {
            var parameters = new NoticeParams();
            if (!SampleTable.TryGetValue(key, out var sample)) return parameters;
            parameters.Level = sample.Level;
            parameters.Amount = sample.Amount;
            parameters.N = sample.N;
            parameters.M = sample.M;
            return parameters;
        }

        static readonly Dictionary<string, (double? Level, double? Amount, double? N, double? M)> SampleTable =
            new Dictionary<string, (double?, double?, double?, double?)>(StringComparer.Ordinal)
            {
                ["news.cockroaches"] = (7, null, null, null),
                ["news.starsUp"] = (null, null, 3, null),
                ["news.bombExploded"] = (7, null, null, null),
                ["news.fire"] = (7, null, null, null),
                ["news.treasure"] = (7, 50000, null, null),
                ["news.morningReport"] = (null, 50000, 3, null),
                ["news.reportPoorUnits"] = (null, null, 3, null),
                ["news.milestoneOffice"] = (null, null, 3, 15),
                ["news.milestoneCondo"] = (null, null, 3, 15),
                ["news.milestoneHotel"] = (null, null, 3, 15),
                ["news.milestoneFood"] = (null, null, 3, 15),
                ["news.milestoneShop"] = (null, null, 3, 15),
                ["news.contractDone"] = (null, 50000, 3, null),
                ["news.awardsWon"] = (null, 50000, 3, null),
                ["news.loanInterest"] = (null, 50000, null, null),
                ["news.requestDone"] = (null, null, 3, null),
                ["news.storyCriticArrives"] = (null, null, 3, null),
                ["news.storyInspectorArrives"] = (null, null, 3, null),
                ["news.storyInfluencerArrives"] = (null, null, 3, null),
                ["news.storyInspectorGood"] = (null, 50000, null, null),
                ["news.storyInspectorBad"] = (null, 50000, null, null),
            };

        /// <summary><c>shaft:auto:cars</c> is (shaft, auto, cars); <c>finance</c> is (finance, null, null).</summary>
        internal static (string Prefix, string? Target, string? Remainder) Split(string token)
        {
            var first = token.IndexOf(':');
            if (first < 0) return (token, null, null);
            var second = token.IndexOf(':', first + 1);
            if (second < 0) return (token.Substring(0, first), token.Substring(first + 1), null);
            return (token.Substring(0, first), token.Substring(first + 1, second - first - 1), token.Substring(second + 1));
        }

        /// <summary>The first unit, person or shaft of the newest frame.</summary>
        string Resolve(string prefix, string token)
        {
            var current = frame() ?? throw new ArgumentException("ui.open " + token + ": there is no frame to take the target from");
            switch (prefix)
            {
                case "unit":
                    var units = current.Layout?.Units;
                    if (units != null && units.Length > 0) return units[0].Id;
                    break;
                case "person":
                    if (current.PeopleCount > 0) return "p" + current.People[0].id.ToString(CultureInfo.InvariantCulture);
                    break;
                case "shaft":
                    var shafts = current.Layout?.Shafts;
                    if (shafts != null && shafts.Length > 0) return shafts[0].Id;
                    break;
                default:
                    throw new ArgumentException("ui.open " + token + ": auto works for unit, person and shaft only");
            }
            throw new ArgumentException("ui.open " + token + ": the tower has no " + prefix);
        }

        static string Point(float[] point) =>
            "[" + point[0].ToString(CultureInfo.InvariantCulture) + ", " + point[1].ToString(CultureInfo.InvariantCulture) + "]";

        static ArgumentException Unhandled(string field, string value) => new ArgumentException("ui." + field + " '" + value + "': nothing in the UI handles it yet");
    }
}
