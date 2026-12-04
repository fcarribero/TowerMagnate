using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The lobby window's data (inspect.ts inspectLobby with status "ok").</summary>
    public sealed class LobbyInspection : IInspectionView<LobbyInspection>
    {
        /// <summary>"l1x40".</summary>
        public string Id = "";
        /// <summary>The base level.</summary>
        public int Level;
        /// <summary>Levels tall.</summary>
        public int Height;
        public int From;
        public int To;
        public readonly List<UpgradeView> Upgrades = new List<UpgradeView>();

        public void CopyFrom(LobbyInspection source)
        {
            Id = source.Id;
            Level = source.Level;
            Height = source.Height;
            From = source.From;
            To = source.To;
            InspectCopy.List(source.Upgrades, Upgrades);
        }
    }
}
