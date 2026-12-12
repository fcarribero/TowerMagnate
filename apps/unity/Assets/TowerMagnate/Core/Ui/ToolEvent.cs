using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>What the pointer did on the tower front.</summary>
    public enum ToolEventKind
    {
        Press,
        Move,
        Release,
        /// <summary>A right click or Esc: the gesture in progress is dropped and nothing more is sent for it.</summary>
        Cancel,
    }

    /// <summary>One pointer event for the current tool, in cell coordinates. ToolInput makes these from TowerCamera.TryPick.</summary>
    public readonly struct ToolEvent
    {
        public readonly ToolEventKind Kind;
        public readonly CellPoint At;

        public ToolEvent(ToolEventKind kind, CellPoint at)
        {
            Kind = kind;
            At = at;
        }

        /// <summary>Hands the event to the tool's state machine.</summary>
        public void SendTo(IToolInput tool)
        {
            switch (Kind)
            {
                case ToolEventKind.Press: tool.Press(At); break;
                case ToolEventKind.Move: tool.Move(At); break;
                case ToolEventKind.Release: tool.Release(At); break;
                case ToolEventKind.Cancel: tool.Cancel(); break;
            }
        }
    }

    /// <summary>
    /// The state machine of a tool that sends commands: BuildInput and DemolishInput. The host hands
    /// OnResult the result of every command the tool sent, in the order it sent them.
    /// </summary>
    public interface IToolInput
    {
        /// <summary>A drag (a run, a zone or a shaft) or a sweep is in progress: Esc cancels it instead of leaving the tool.</summary>
        bool Active { get; }

        void Press(CellPoint at);
        void Move(CellPoint at);
        void Release(CellPoint at);
        void Cancel();
        void OnResult(CommandResult result);
    }
}
