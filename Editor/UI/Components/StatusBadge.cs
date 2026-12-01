using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    static class StatusBadge
    {
        internal enum Severity
        {
            Advisory,
            Pass,
            Fail,
            Wait,
            Gated,
        }

        internal static VisualElement Create(string text, Severity severity)
        {
            var pill = new VisualElement();
            pill.AddToClassList("sorolla-badge");
            pill.AddToClassList(ClassFor(severity));

            var label = new Label(text);
            label.AddToClassList("sorolla-badge-label");
            pill.Add(label);
            return pill;
        }

        static string ClassFor(Severity severity) => severity switch
        {
            Severity.Fail => "sorolla-badge-fail",
            Severity.Advisory => "sorolla-badge-warn",
            Severity.Pass => "sorolla-badge-pass",
            Severity.Wait => "sorolla-badge-wait",
            _ => "sorolla-badge-gated",
        };
    }
}
