using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// A notice the tower keeps, as the web's snapshot sends it (snapshot.ts noticeView) plus the
    /// alert flag of noticeModel.ts noticeFromView.
    /// </summary>
    public sealed class StoredNotice
    {
        /// <summary>"n&lt;step&gt;.&lt;index&gt;", unique within the tower.</summary>
        public string Id = "";
        /// <summary>The news key, such as "news.fire".</summary>
        public string Key = "";
        public double Step;
        /// <summary>The param texts of notice-params.ts: "level" as the ruler label, "amount" as money, "n", "m" and "option".</summary>
        public Dictionary<string, string> Params = new Dictionary<string, string>();
        public string? UnitId;
        /// <summary>True for the keys whose news rule is an alert (bomb, fire, negative balance and the like).</summary>
        public bool Alert;
    }

    /// <summary>
    /// The tower's stored notices, oldest first, for seeding Avisos when a tower loads. One-off and
    /// allocating: the UI asks once per tower.
    /// </summary>
    public sealed class NoticesQuery : SimQuery<StoredNotice[]>
    {
        internal override StoredNotice[] Run(TowerState state)
        {
            var notices = new StoredNotice[state.Notices.Count];
            for (var index = 0; index < notices.Length; index++)
            {
                var notice = state.Notices[index];
                notices[index] = new StoredNotice
                {
                    Id = notice.Id,
                    Key = notice.Key,
                    Step = notice.Step,
                    Params = ParamTexts(notice.Params),
                    UnitId = notice.UnitId,
                    Alert = NewsRules.Rules.TryGetValue(notice.Key, out var rule) && rule != null && rule.Alert,
                };
            }
            return notices;
        }

        /// <summary>notice-params.ts noticeParamTexts: the ruler label of a level and money as text.</summary>
        internal static Dictionary<string, string> ParamTexts(NoticeParams? source)
        {
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            if (source == null) return texts;
            if (source.Level != null) texts["level"] = LevelLabel(source.Level.Value);
            if (source.Amount != null) texts["amount"] = UiFormat.Money(source.Amount.Value);
            if (source.N != null) texts["n"] = JsNumber.ToJsString(source.N.Value);
            if (source.M != null) texts["m"] = JsNumber.ToJsString(source.M.Value);
            if (source.Option != null) texts["option"] = source.Option;
            return texts;
        }

        /// <summary>levels.ts levelLabel: "S3" below ground, the number above.</summary>
        static string LevelLabel(double level) =>
            level < 0 ? "S" + JsNumber.ToJsString(-level) : JsNumber.ToJsString(level);
    }
}
