using System;
using System.Reflection;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The draws of a UI Toolkit panel in its last repaint, read from UI Toolkit's own counters
    /// (UIRenderDevice.GatherDrawStatistics) by reflection, since a player lists no Render profiler
    /// counters. Internal API: a Unity version that renames any step returns null with the reason.
    /// Allocates; the perf recorder calls it only after the measured frames.
    /// </summary>
    public static class UiDrawStats
    {
        public sealed class Numbers
        {
            /// <summary>Ranges of the panel's draw commands; each is one draw call on the GPU.</summary>
            public long DrawRanges;
            /// <summary>Calls that submitted those ranges.</summary>
            public long DrawRangeCalls;
            /// <summary>Draws made outside the batches (immediate-mode content).</summary>
            public long ImmediateDraws;
            public long Commands;
            public long DrawCommands;
            public long MaterialSets;

            /// <summary>The panel's draw calls: its ranges and its immediate draws.</summary>
            public long DrawCalls => DrawRanges + ImmediateDraws;
        }

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>The numbers of the panel's last repaint, or null with the reason in error.</summary>
        public static Numbers? Read(IPanel? panel, out string? error)
        {
            error = null;
            try
            {
                if (panel == null)
                {
                    error = "no panel";
                    return null;
                }
                var getUpdater = panel.GetType().GetMethod("GetUpdater", Any);
                if (getUpdater == null) return Fail("no GetUpdater on " + panel.GetType().Name, out error);
                var phaseType = getUpdater.GetParameters()[0].ParameterType;
                var updater = getUpdater.Invoke(panel, new[] { Enum.Parse(phaseType, "Repaint") });
                if (updater == null) return Fail("no repaint updater", out error);
                var manager = Member(updater, "renderTreeManager") ?? Member(updater, "renderChain");
                if (manager == null) return Fail("no render tree manager on " + updater.GetType().Name, out error);
                var device = Member(manager, "device");
                if (device == null) return Fail("no render device on " + manager.GetType().Name, out error);
                var gather = device.GetType().GetMethod("GatherDrawStatistics", Any);
                if (gather == null) return Fail("no GatherDrawStatistics on " + device.GetType().Name, out error);
                var stats = gather.Invoke(gather.IsStatic ? null : device, null);
                if (stats == null) return Fail("no statistics", out error);
                return new Numbers
                {
                    DrawRanges = Field(stats, "drawRangeCount"),
                    DrawRangeCalls = Field(stats, "drawRangeCallCount"),
                    ImmediateDraws = Field(stats, "immediateDraws"),
                    Commands = Field(stats, "commandCount"),
                    DrawCommands = Field(stats, "drawCommandCount"),
                    MaterialSets = Field(stats, "materialSetCount"),
                };
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return null;
            }
        }

        static Numbers? Fail(string reason, out string? error)
        {
            error = reason;
            return null;
        }

        static object? Member(object target, string name)
        {
            var type = target.GetType();
            var property = type.GetProperty(name, Any);
            if (property != null) return property.GetValue(target);
            var field = type.GetField(name, Any);
            return field?.GetValue(target);
        }

        static long Field(object stats, string name)
        {
            var field = stats.GetType().GetField(name, Any);
            return field == null ? -1 : Convert.ToInt64(field.GetValue(stats));
        }
    }
}
