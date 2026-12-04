using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using Notice = TowerMagnate.Client.Core.Ui.Notice;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The decision and information dialogs (the web's DecisionDialogs.tsx and InfoDialogs.tsx) on
    /// the DialogHost, in two slots: the information messages one at a time in arrival order, and
    /// the open decisions one at a time, always in front of the message (the web shows both, the
    /// decision on top). Decisions come from the status block, so a loaded tower with an open decision
    /// shows it; a button sends AnswerEventCommand through UiCommands (a refusal such as
    /// EVENT_EXPIRED shows its toast there). A decision that closes, by an answer or at its
    /// deadline, closes its dialog; at the deadline the news line gets the web's wording of the
    /// option applied. The new-stars message holds the tower's clock: its button sends
    /// AcceptStarsCommand. Opening a dialog never sends a command. A newer TowerEpoch forgets what
    /// was shown, answered or welcomed, so the next tower gets its own dialogs.
    /// </summary>
    public sealed class EventDialogsPresenter
    {
        public const string DecisionIdPrefix = "decision-";
        public const string InfoIdPrefix = "info-";

        /// <summary>The shot driver's dialog ids.</summary>
        public static readonly string[] ShotIds = { DecisionModel.Bomb, DecisionModel.Fire, "starsUp", "towerRank", "welcome" };

        readonly DialogHost dialogs;
        readonly StringTable strings;
        readonly UiCommands commands;
        readonly Action<Notice> addNotice;
        readonly InfoDialogModel info;
        /// <summary>Decisions the player answered (or a shot hid), kept while they are still open.</summary>
        readonly HashSet<string> answered = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>The kind of each decision seen on this tower, for the timed-out notice.</summary>
        readonly Dictionary<string, string> kinds = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>The ids of the decisions open at the last status block.</summary>
        readonly List<string> openIds = new List<string>();
        readonly List<string> scratch = new List<string>();

        int epoch = UiEpoch.None;
        bool towerSeen;
        int statusVersion = -1;
        int stars;
        int infoSerial;
        string? infoDialogId;
        InfoMessage? shownInfo;
        string? decisionDialogId;
        string? shownEventId;
        int shownDay;
        /// <summary>The kind of the last decision that closed at its deadline, until its notice comes.</summary>
        string? timedOutKind;
        /// <summary>The decision kind a shot asked for, until it shows.</summary>
        string? shotKind;

        /// <param name="addNotice">Adds a notice the client words itself to Avisos and the news line.</param>
        public EventDialogsPresenter(DialogHost dialogs, StringTable strings, UiCommands commands, Action<Notice> addNotice)
        {
            this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.commands = commands ?? throw new ArgumentNullException(nameof(commands));
            this.addNotice = addNotice ?? throw new ArgumentNullException(nameof(addNotice));
            info = new InfoDialogModel(strings);
        }

        /// <summary>The DialogHost id of the information message on screen, or null.</summary>
        public string? ShownInfoDialogId => infoDialogId;

        /// <summary>The DialogHost id of the decision on screen, or null.</summary>
        public string? ShownDecisionDialogId => decisionDialogId;

        /// <summary>The event id of the decision on screen, or null.</summary>
        public string? ShownEventId => shownEventId;

        /// <summary>The information message on screen, or null.</summary>
        public InfoMessage? ShownInfo => shownInfo;

        /// <summary>True once a shot's dialog is on screen.</summary>
        public bool ShotSettled =>
            (shotKind == null || (shownEventId != null && kinds.TryGetValue(shownEventId, out var kind) && kind == shotKind)) &&
            (info.Current == null || infoDialogId != null);

        /// <summary>
        /// Once a frame (Running frames only): the first frame of a tower queues the welcome or the
        /// pending stars, a new status block opens or closes decisions, and each empty slot shows its
        /// next dialog. A steady frame compares a few numbers and allocates nothing.
        /// </summary>
        public void Refresh(RenderFrame frame)
        {
            if (frame == null || frame.Phase != HostPhase.Running) return;
            if (frame.TowerEpoch != epoch)
            {
                if (epoch != UiEpoch.None && frame.TowerEpoch < epoch) return;
                BeginEpoch(frame.TowerEpoch);
            }
            var status = frame.Ui.Status;
            stars = status.Stars;
            if (!towerSeen && frame.Layout != null)
            {
                towerSeen = true;
                info.OnTowerShown(frame.Step, frame.Layout.Units.Length, frame.StarsPending, status.Stars);
            }
            if (status.Version != statusVersion)
            {
                statusVersion = status.Version;
                SyncDecisions(status.Decisions);
            }
            if (shownEventId != null && DecisionModel.DayOf(frame.Step) != shownDay) RewordDeadline(status.Decisions, frame.Step);
            // The message first, so a decision shown in the same frame lands in front of it.
            if (infoDialogId == null) ShowNextInfo();
            if (decisionDialogId == null) ShowNextDecision(status.Decisions, frame.Step);
        }

        /// <summary>
        /// SimHost.EventRaised, after UiEpoch saw the epoch: decision kinds, the close of a decision
        /// (at once, before the next status block), the timed-out notice, and the information
        /// messages of new stars and the wedding.
        /// </summary>
        public void OnEvent(EngineEvent engineEvent, int towerEpoch)
        {
            if (engineEvent == null) throw new ArgumentNullException(nameof(engineEvent));
            if (epoch != UiEpoch.None && towerEpoch < epoch) return;
            if (towerEpoch != epoch) BeginEpoch(towerEpoch);
            switch (engineEvent)
            {
                case DecisionOpenedEvent opened:
                    kinds[opened.EventId] = opened.Kind;
                    break;
                case DecisionClosedEvent closed:
                    // An answer carries its command's id; a close without one is the deadline's default.
                    timedOutKind = closed.CommandId == null && kinds.TryGetValue(closed.EventId, out var kind) ? kind : null;
                    answered.Add(closed.EventId);
                    if (shownEventId == closed.EventId) CloseDecision();
                    break;
                case NewsEvent news when news.Key == StringKeys.NewsDecisionDefault:
                    var choice = news.Params?.Option;
                    if (timedOutKind != null && choice != null) addNotice(DecisionModel.TimedOutNotice(strings, timedOutKind, choice, news.Step));
                    timedOutKind = null;
                    break;
                default:
                    info.OnEvent(engineEvent);
                    break;
            }
        }

        /// <summary>Answers a decision: hides its dialog and sends the choice.</summary>
        internal void Answer(string eventId, string choice)
        {
            answered.Add(eventId);
            if (shownEventId == eventId) CloseDecision();
            commands.Submit(new AnswerEventCommand { EventId = eventId, Choice = choice });
        }

        /// <summary>
        /// A shot's reset: closes what shows, drops the queued messages, counts the welcome as shown
        /// and hides the decisions open now, so a shot shows only the dialog it asks for.
        /// </summary>
        public void ResetForShot()
        {
            CloseInfoDialog();
            CloseDecision();
            info.Clear(welcomed: true);
            towerSeen = true;
            foreach (var id in openIds) answered.Add(id);
            shotKind = null;
        }

        /// <summary>
        /// The shot driver's dialog: bomb and fire show the tower's open decision of that kind (a
        /// shot opens it with the console's event line); starsUp, towerRank and welcome queue their
        /// message, starsUp at the tower's rating (3 when it has no stars dialog).
        /// </summary>
        public void ShowForShot(string id)
        {
            switch (id)
            {
                case DecisionModel.Bomb:
                case DecisionModel.Fire:
                    shotKind = id;
                    foreach (var open in openIds)
                    {
                        if (kinds.TryGetValue(open, out var kind) && kind == id) answered.Remove(open);
                    }
                    break;
                case "starsUp":
                    info.Push(InfoDialogModel.StarsUpMessage(InfoDialogModel.HasStarsDialog(stars) ? stars : 3, strings));
                    break;
                case "towerRank":
                    info.Push(InfoDialogModel.TowerRankMessage(strings));
                    break;
                case "welcome":
                    info.Push(InfoDialogModel.WelcomeMessage(strings));
                    break;
                default:
                    throw new ArgumentException("no event dialog " + id, nameof(id));
            }
        }

        void BeginEpoch(int towerEpoch)
        {
            CloseInfoDialog();
            CloseDecision();
            epoch = towerEpoch;
            towerSeen = false;
            statusVersion = -1;
            answered.Clear();
            kinds.Clear();
            openIds.Clear();
            timedOutKind = null;
            shotKind = null;
            info.Clear();
        }

        /// <summary>Notes the open decisions; forgets answers to closed ones and closes a dialog whose decision closed.</summary>
        void SyncDecisions(List<ActiveDecision> decisions)
        {
            openIds.Clear();
            foreach (var decision in decisions)
            {
                openIds.Add(decision.Id);
                kinds[decision.Id] = decision.Kind;
            }
            scratch.Clear();
            foreach (var id in answered)
            {
                if (!openIds.Contains(id)) scratch.Add(id);
            }
            foreach (var id in scratch) answered.Remove(id);
            if (shownEventId != null && !openIds.Contains(shownEventId)) CloseDecision();
        }

        void ShowNextInfo()
        {
            var message = info.Current;
            if (message != null) ShowInfo(message);
        }

        void ShowNextDecision(List<ActiveDecision> decisions, double step)
        {
            foreach (var decision in decisions)
            {
                if (answered.Contains(decision.Id)) continue;
                ShowDecision(decision, step);
                if (shotKind == decision.Kind) shotKind = null;
                return;
            }
        }

        /// <summary>
        /// The deadline line names the weekday only while the deadline is on another day: a new day
        /// words it again, in place, so the dialog keeps its place in the stack and the focus stays.
        /// </summary>
        void RewordDeadline(List<ActiveDecision> decisions, double step)
        {
            shownDay = DecisionModel.DayOf(step);
            foreach (var decision in decisions)
            {
                if (decision.Id != shownEventId) continue;
                dialogs.SetDeadline(decisionDialogId!, DecisionModel.DeadlineText(strings, step, decision.DeadlineStep));
                return;
            }
        }

        void ShowDecision(ActiveDecision decision, double step)
        {
            var view = DecisionModel.Build(decision, step, strings);
            var buttons = new DialogButton[view.Choices.Count];
            for (var index = 0; index < buttons.Length; index++)
            {
                var choice = view.Choices[index].Id;
                var eventId = view.EventId;
                buttons[index] = new DialogButton(strings.UpperOf(view.Choices[index].Label), () => Answer(eventId, choice), index == buttons.Length - 1);
            }
            var spec = new DialogSpec(DecisionIdPrefix + view.EventId, DialogKind.Decision, strings.UpperOf(view.Title), view.Body, buttons, buttons.Length - 1, view.Deadline);
            dialogs.Show(spec);
            decisionDialogId = spec.Id;
            shownEventId = view.EventId;
            shownDay = DecisionModel.DayOf(step);
        }

        void ShowInfo(InfoMessage message)
        {
            var label = strings.Upper(message.Stars != null ? StringKeys.AcceptContinue : StringKeys.Accept);
            var buttons = new[] { new DialogButton(label, () => CloseInfo(message), true) };
            var spec = new DialogSpec(InfoIdPrefix + (++infoSerial).ToString(System.Globalization.CultureInfo.InvariantCulture), DialogKind.Information,
                strings.UpperOf(message.Title), message.Body, buttons, 0)
            {
                // A new rating holds the clock: the web's modal, unclosable message.
                Scrim = message.Stars != null,
                Closable = message.Stars == null,
            };
            dialogs.Show(spec);
            infoDialogId = spec.Id;
            shownInfo = message;
            // A decision stays in front of a message that comes after it.
            if (decisionDialogId != null) dialogs.BringToFront(decisionDialogId);
        }

        void CloseInfo(InfoMessage message)
        {
            if (shownInfo == message)
            {
                infoDialogId = null;
                shownInfo = null;
            }
            if (info.Current == message) info.CloseCurrent();
            if (message.Stars != null) commands.Submit(new AcceptStarsCommand());
        }

        void CloseInfoDialog()
        {
            if (infoDialogId != null) dialogs.Close(infoDialogId);
            infoDialogId = null;
            shownInfo = null;
        }

        void CloseDecision()
        {
            if (decisionDialogId != null) dialogs.Close(decisionDialogId);
            decisionDialogId = null;
            shownEventId = null;
        }
    }
}
