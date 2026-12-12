using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The one way the UI sends engine commands: SimHost.Submit, and on the result the feedback the
    /// web's useBuildFeedback gives. A refusal shows its error in the toast (error.unknown for a code
    /// without a text); an acceptance that cost money shows <c>-$X</c> at the anchor, one that paid
    /// back money <c>+$X</c>; without an anchor there is no floating amount. Then onResult runs. A
    /// result that comes back after the tower changed (a new TowerEpoch) shows nothing, since it
    /// belongs to a tower that is gone, but onResult still runs.
    /// <para>
    /// It is also the Topadora's IUnitDealsSource: the deals of the units a demolition asks about
    /// come from a UnitDealsQuery asked of the host when the release needs them, so the publish path
    /// pays nothing for them.
    /// </para>
    /// </summary>
    public sealed class UiCommands : IUnitDealsSource
    {
        readonly Func<SimHost?> host;
        readonly Func<RenderFrame?> frame;
        readonly StringTable strings;
        readonly ToastPresenter toasts;
        readonly FloatingAmounts floats;

        /// <param name="host">The host once it runs, else null.</param>
        /// <param name="frame">The newest frame, for the tower epoch.</param>
        public UiCommands(Func<SimHost?> host, Func<RenderFrame?> frame, StringTable strings, ToastPresenter toasts, FloatingAmounts floats)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.toasts = toasts ?? throw new ArgumentNullException(nameof(toasts));
            this.floats = floats ?? throw new ArgumentNullException(nameof(floats));
        }

        /// <summary>The commands sent as one gesture, which play one sound between them (AudioDirector reads it).</summary>
        public SfxGroups Sounds { get; } = new SfxGroups();

        /// <summary>
        /// Sends a command. anchor is the top center of the new or removed object, where a floating
        /// amount rises from (CommandAnchor). Without a running host the command is refused at once
        /// with INVALID_COMMAND, through the same toast. A command with a soundGroup plays its sound
        /// only if no other command of that group has. A quiet command shows no toast and no floating
        /// amount: the caller reports the gesture's result itself.
        /// </summary>
        public void Submit(Command command, Vec3? anchor = null, Action<CommandResult>? onResult = null, string? soundGroup = null, bool quiet = false)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (soundGroup != null) Sounds.Join(command, soundGroup);
            var epoch = Epoch();
            var target = host();
            if (target == null)
            {
                Finish(CommandResult.Rejected("", 0, ErrorCodes.InvalidCommand), anchor, epoch, onResult, quiet);
                return;
            }
            target.Submit(command, result => Finish(result, anchor, epoch, onResult, quiet));
        }

        /// <summary>A command given as JSON (the dev console's cmd), with the same toast on a refusal and no floating amount.</summary>
        public void SubmitJson(string json, Action<CommandResult>? onResult = null)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var epoch = Epoch();
            var target = host();
            if (target == null)
            {
                Finish(CommandResult.Rejected("", 0, ErrorCodes.InvalidCommand), null, epoch, onResult, false);
                return;
            }
            target.SubmitJson(json, result => Finish(result, null, epoch, onResult, false));
        }

        /// <summary>The feedback of a result: the toast for a refusal, a floating amount for money moved.</summary>
        public void Report(CommandResult result, Vec3? anchor)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (!result.Ok)
            {
                toasts.Show(strings.Error(result.Error));
                return;
            }
            if (!anchor.HasValue) return;
            var cost = result.Cost ?? 0;
            var refund = result.Refund ?? 0;
            if (cost > 0) floats.Cost(cost, anchor.Value);
            else if (refund > 0) floats.Refund(refund, anchor.Value);
        }

        void Finish(CommandResult result, Vec3? anchor, int epoch, Action<CommandResult>? onResult, bool quiet)
        {
            if (!quiet && epoch == Epoch()) Report(result, anchor);
            onResult?.Invoke(result);
        }

        /// <summary>
        /// Asks the host for the deals of the units. Without a host ready gets null (nothing rented, a
        /// buyback at 0, which the engine refuses like any command sent without a host). An answer for
        /// a tower that is gone, or a query that failed, calls nothing.
        /// </summary>
        public void Load(IReadOnlyList<string> unitIds, Action<IUnitDeals?> ready)
        {
            if (unitIds == null) throw new ArgumentNullException(nameof(unitIds));
            if (ready == null) throw new ArgumentNullException(nameof(ready));
            var target = host();
            if (target == null)
            {
                ready(null);
                return;
            }
            var epoch = Epoch();
            target.Ask(new UnitDealsQuery(unitIds), answer =>
            {
                if (Epoch() == epoch) ready(answer);
            }, error => UnityEngine.Debug.LogWarning("UiCommands: the deals query failed: " + error));
        }

        int Epoch() => frame()?.TowerEpoch ?? 0;
    }
}
