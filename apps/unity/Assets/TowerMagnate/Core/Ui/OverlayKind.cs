namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The six overlays of the selector, in its order (ui.md section 7). Evaluación, Precios and
    /// Hotel draw a checker over the units; Ruido and Suciedad are the heat maps. Choosing one is
    /// view state of this client (SimHost.SetOverlay), never a game command.
    /// </summary>
    public enum OverlayKind
    {
        Normal,
        Evaluation,
        Price,
        Hotel,
        Noise,
        Dirt,
    }
}
