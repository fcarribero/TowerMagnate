namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The seven overlays of the selector, in its order (ui.md section 7). Evaluación, Precios and
    /// Hotel draw a checker over the units; Ruido and Suciedad are the heat maps; Estrés darkens the
    /// tower and draws the people as silhouettes from black to red by their stress
    /// (StressViewRenderer). Choosing one is view state of this client (SimHost.SetOverlay), never a
    /// game command.
    /// </summary>
    public enum OverlayKind
    {
        Normal,
        Evaluation,
        Price,
        Hotel,
        Noise,
        Dirt,
        Stress,
    }
}
