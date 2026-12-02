using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of layout-changes.ts.</summary>
    public static class LayoutChanges
    {
        /// <summary>Commands that change the layout: what the transport graph and unit routes are built from.</summary>
        private static readonly string[] LayoutCommands =
        {
            "buildFloor",
            "buildLobby",
            "buildTransport",
            "buildUnit",
            "buildShaft",
            "resizeShaft",
            "demolish",
            "configureShaft",
            "setShaftEnabled",
        };

        public static bool IsLayoutCommand(string commandType) => Array.IndexOf(LayoutCommands, commandType) >= 0;

        /// <summary>A fire or a bomb turns cells to ruins and can destroy units.</summary>
        public static bool IsLayoutEvent(EngineEvent engineEvent) => engineEvent.Type == "disaster";
    }
}
