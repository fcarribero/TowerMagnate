using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>An information dialog: its words, and the rating of a new-stars message.</summary>
    public sealed class InfoMessage
    {
        public InfoMessage(string title, string body, int? stars = null)
        {
            Title = title;
            Body = body;
            Stars = stars;
        }

        public string Title { get; }

        public string Body { get; }

        /// <summary>A new rating: the engine holds the clock until the player accepts it. Null for the other messages.</summary>
        public int? Stars { get; }
    }

    /// <summary>
    /// The information dialogs (the web's infoDialogModel.ts and InfoDialogs.tsx): new stars from 2
    /// to 5, the tower rank after the wedding, the welcome of a new tower, and the stars message of
    /// a tower loaded while it waited for the player to accept a rating. Messages queue up in
    /// arrival order and show one at a time; Current is the one to show.
    /// </summary>
    public sealed class InfoDialogModel
    {
        readonly StringTable strings;
        readonly List<InfoMessage> queue = new List<InfoMessage>();
        bool welcomed;

        public InfoDialogModel(StringTable strings)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
        }

        /// <summary>The message to show, or null.</summary>
        public InfoMessage? Current => queue.Count == 0 ? null : queue[0];

        public int Count => queue.Count;

        /// <summary>Queues the message an event opens, if any.</summary>
        public void OnEvent(EngineEvent engineEvent)
        {
            var message = MessageForEvent(engineEvent, strings);
            if (message == null) return;
            // The loaded tower's pending rating may have queued the same stars first.
            if (message.Stars != null && HasStars(message.Stars.Value)) return;
            queue.Add(message);
        }

        /// <summary>
        /// The first frame of a tower: the welcome when nothing ran or was built yet (once per
        /// tower), and the stars message when the tower was saved while it waited for the player.
        /// </summary>
        public void OnTowerShown(double step, int unitCount, bool starsPending, int stars)
        {
            if (!welcomed && IsNewTower(step, unitCount))
            {
                welcomed = true;
                queue.Add(WelcomeMessage(strings));
            }
            if (!starsPending) return;
            var pending = PendingStarsMessage(stars, strings);
            if (pending == null || HasAnyStars()) return;
            queue.Add(pending);
        }

        /// <summary>Queues a message as it is (the shots' samples).</summary>
        public void Push(InfoMessage message) => queue.Add(message ?? throw new ArgumentNullException(nameof(message)));

        /// <summary>Drops the current message, once the player closed it.</summary>
        public void CloseCurrent()
        {
            if (queue.Count > 0) queue.RemoveAt(0);
        }

        /// <summary>Drops every message. With welcomed, the welcome counts as shown (a shot's reset).</summary>
        public void Clear(bool welcomed = false)
        {
            queue.Clear();
            this.welcomed = welcomed;
        }

        bool HasStars(int stars)
        {
            foreach (var message in queue)
            {
                if (message.Stars == stars) return true;
            }
            return false;
        }

        bool HasAnyStars()
        {
            foreach (var message in queue)
            {
                if (message.Stars != null) return true;
            }
            return false;
        }

        /// <summary>STAR_DIALOG_RATINGS: the ratings with the new-stars message; 6 comes from the wedding and has its own.</summary>
        public static bool HasStarsDialog(int stars) => stars >= 2 && stars <= 5;

        /// <summary>The names of the units, not transports, a rating unlocks, in catalog order.</summary>
        public static List<string> UnitsUnlockedAt(int stars, StringTable strings)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var names = new List<string>();
            foreach (var type in Units.UnitTypes)
            {
                var unit = Balance.UnitCatalog[type];
                if ((int)unit.UnlockStars != stars || unit.Category == "transport") continue;
                names.Add(strings.Get("unit." + type));
            }
            return names;
        }

        public static InfoMessage StarsUpMessage(int stars, StringTable strings)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var n = stars.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return new InfoMessage(
                strings.Format(StringKeys.StarsUpTitle, ("n", n)),
                strings.Format(StringKeys.StarsUpBody, ("n", n), ("units", string.Join(", ", UnitsUnlockedAt(stars, strings)))),
                stars);
        }

        public static InfoMessage TowerRankMessage(StringTable strings) =>
            new InfoMessage(strings.Get(StringKeys.TowerRankTitle), strings.Get(StringKeys.TowerRankBody));

        public static InfoMessage WelcomeMessage(StringTable strings) =>
            new InfoMessage(strings.Get(StringKeys.WelcomeTitle), strings.Get(StringKeys.WelcomeBody));

        /// <summary>The rating message of a tower saved while it waited for the player to accept it; null for ratings without one.</summary>
        public static InfoMessage? PendingStarsMessage(int stars, StringTable strings) =>
            HasStarsDialog(stars) ? StarsUpMessage(stars, strings) : null;

        /// <summary>The message an event opens: new stars from 2 to 5, or the tower rank on the wedding; else null.</summary>
        public static InfoMessage? MessageForEvent(EngineEvent engineEvent, StringTable strings)
        {
            switch (engineEvent)
            {
                case StarsChangedEvent changed when changed.Stars == Math.Floor(changed.Stars) && HasStarsDialog((int)changed.Stars):
                    return StarsUpMessage((int)changed.Stars, strings);
                case WeddingCompletedEvent _:
                    return TowerRankMessage(strings);
                default:
                    return null;
            }
        }

        /// <summary>messagesForEvents: the messages a batch of events opens, in arrival order.</summary>
        public static List<InfoMessage> MessagesForEvents(IEnumerable<EngineEvent> events, StringTable strings)
        {
            var messages = new List<InfoMessage>();
            foreach (var engineEvent in events)
            {
                var message = MessageForEvent(engineEvent, strings);
                if (message != null) messages.Add(message);
            }
            return messages;
        }

        /// <summary>A tower that has not run a single step and has nothing built yet.</summary>
        public static bool IsNewTower(double step, int unitCount) => step == 0 && unitCount == 0;
    }
}
