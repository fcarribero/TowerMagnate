using System;
using System.Collections.Generic;
using System.Globalization;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One button of a decision: the option sent with AnswerEventCommand and its words.</summary>
    public readonly struct DecisionChoice
    {
        public DecisionChoice(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }

        public string Label { get; }
    }

    /// <summary>The words of an open decision's dialog, before any upper-casing.</summary>
    public sealed class DecisionView
    {
        public DecisionView(string eventId, string kind, string title, string body, string deadline, IReadOnlyList<DecisionChoice> choices)
        {
            EventId = eventId;
            Kind = kind;
            Title = title;
            Body = body;
            Deadline = deadline;
            Choices = choices;
        }

        public string EventId { get; }

        /// <summary>"bomb" or "fire".</summary>
        public string Kind { get; }

        public string Title { get; }

        public string Body { get; }

        /// <summary>"Respondé antes de las 13:00", or with the weekday when the deadline falls on another day.</summary>
        public string Deadline { get; }

        /// <summary>Left to right; the last one is the default the game applies at the deadline.</summary>
        public IReadOnlyList<DecisionChoice> Choices { get; }
    }

    /// <summary>
    /// The decision dialogs' words (the web's decisionModel.ts): the title, the body with the ransom
    /// or the floor, the deadline line and the option labels; and the notice of a decision that ran
    /// out of time, which the web words from the decision's kind (useNotices.ts).
    /// </summary>
    public static class DecisionModel
    {
        public const string Bomb = "bomb";
        public const string Fire = "fire";

        /// <summary>OPTION_KEYS: the label key of each option of each kind.</summary>
        static readonly Dictionary<string, Dictionary<string, string>> OptionKeys = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
        {
            [Bomb] = new Dictionary<string, string>(StringComparer.Ordinal) { ["pay"] = StringKeys.BombPay, ["refuse"] = StringKeys.BombRefuse },
            [Fire] = new Dictionary<string, string>(StringComparer.Ordinal) { ["helicopter"] = StringKeys.FireHelicopter, ["burn"] = StringKeys.FireBurn },
        };

        /// <summary>The dialog of an open decision at the current step.</summary>
        public static DecisionView Build(ActiveDecision decision, double step, StringTable strings)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var ransom = Ransom(decision);
            var level = Level(decision);
            var options = decision.Options ?? Array.Empty<string>();
            var choices = new DecisionChoice[options.Length];
            for (var index = 0; index < options.Length; index++)
            {
                choices[index] = new DecisionChoice(options[index], OptionLabel(strings, decision.Kind, options[index], ransom));
            }
            return new DecisionView(decision.Id, decision.Kind, Title(strings, decision.Kind), Body(strings, decision.Kind, ransom, level),
                DeadlineText(strings, step, decision.DeadlineStep), choices);
        }

        /// <summary>decisionParams: the ransom of a bomb as money, when the tower set one.</summary>
        public static string? Ransom(ActiveDecision decision) => decision.Amount > 0 ? UiFormat.Money(decision.Amount) : null;

        /// <summary>decisionParams: the floor of a fire, when it has one.</summary>
        public static int? Level(ActiveDecision decision) => decision.Amount > 0 || decision.Level == 0 ? (int?)null : decision.Level;

        /// <summary><c>dialog.&lt;kind&gt;.title</c>.</summary>
        public static string Title(StringTable strings, string kind) => strings.Get("dialog." + kind + ".title");

        /// <summary>optionLabel: the words of an option; the option itself for one the table does not know.</summary>
        public static string OptionLabel(StringTable strings, string kind, string option, string? ransom = null)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            if (!OptionKeys.TryGetValue(kind, out var keys) || !keys.TryGetValue(option, out var key)) return option;
            if (key == StringKeys.BombPay)
            {
                return ransom == null ? strings.Get(StringKeys.BombPayUnpriced) : strings.Format(StringKeys.BombPay, ("ransom", ransom));
            }
            return strings.Get(key);
        }

        /// <summary>decisionBody: names the ransom or the floor only when the tower gave them.</summary>
        public static string Body(StringTable strings, string kind, string? ransom, int? level)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            if (kind == Bomb)
            {
                return ransom == null ? strings.Get(StringKeys.BombBodyUnpriced) : strings.Format(StringKeys.BombBody, ("ransom", ransom));
            }
            return level == null
                ? strings.Get(StringKeys.FireBodyUnlocated)
                : strings.Format(StringKeys.FireBody, ("level", level.Value.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>deadlineText: the time alone on the same day, with the weekday on another day.</summary>
        public static string DeadlineText(StringTable strings, double nowStep, double deadlineStep)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var time = UiFormat.Time(deadlineStep);
            var deadlineDay = DayOf(deadlineStep);
            if (DayOf(nowStep) == deadlineDay) return strings.Format(StringKeys.DeadlineToday, ("time", time));
            return strings.Format(StringKeys.DeadlineOtherDay, ("weekday", CalendarText.Weekday(strings, CalendarText.WeekdayOf(deadlineDay))), ("time", time));
        }

        /// <summary>The day number of a step, as the deadline line compares days.</summary>
        public static int DayOf(double step) => (int)Math.Floor(step / CalendarText.StepsPerDay);

        /// <summary>
        /// The news line of a decision that closed at its deadline: <c>news.decisionDefault</c> with
        /// the applied option worded from the decision's kind, without a ransom (useNotices.ts).
        /// </summary>
        public static Notice TimedOutNotice(StringTable strings, string kind, string choice, double step)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var texts = new Dictionary<string, string>(StringComparer.Ordinal) { ["option"] = OptionLabel(strings, kind, choice) };
            return ClientEvents.Make(null, StringKeys.NewsDecisionDefault, texts, step, null, ClientEvents.IsAlert(StringKeys.NewsDecisionDefault), strings);
        }
    }
}
