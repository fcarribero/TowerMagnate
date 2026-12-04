namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// One line of news as the news line and the Avisos window show it: the text already filled in
    /// from the string table, and the weekday and time stamp of the step it happened at.
    /// </summary>
    public sealed class Notice
    {
        /// <summary>"n&lt;step&gt;.&lt;index&gt;" for a notice the tower stored; null for one made from a live event.</summary>
        public string? Id;
        /// <summary>The news key, such as "news.fire".</summary>
        public string Key = "";
        /// <summary>The body text of the news key with its parameters filled in (the key itself when the table has no text).</summary>
        public string Text = "";
        /// <summary>The weekday and game time, such as "Lun 08:30".</summary>
        public string Stamp = "";
        /// <summary>True for the news rules that are alerts: shown in the alert color.</summary>
        public bool Alert;
        public string? UnitId;
        public double Step;
    }
}
