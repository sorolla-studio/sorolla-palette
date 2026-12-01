using System;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    static class SectionHeader
    {
        internal static VisualElement Create(string label, string actionLabel = null, Action onAction = null)
        {
            var row = new VisualElement();
            row.AddToClassList("sorolla-section-header");

            var labelElement = new Label(label.ToUpperInvariant());
            labelElement.AddToClassList("sorolla-section-header-label");
            row.Add(labelElement);

            var rule = new VisualElement();
            rule.AddToClassList("sorolla-section-header-rule");
            row.Add(rule);

            if (!string.IsNullOrEmpty(actionLabel))
            {
                var action = new Button(onAction) { text = actionLabel };
                action.AddToClassList("sorolla-section-header-action");
                action.AddToClassList("sorolla-button-small");
                row.Add(action);
            }

            return row;
        }
    }
}
