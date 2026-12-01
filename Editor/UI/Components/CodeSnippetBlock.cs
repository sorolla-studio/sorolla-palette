using UnityEngine;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    static class CodeSnippetBlock
    {
        internal static VisualElement Create(string title, string code)
        {
            var card = new VisualElement();
            card.AddToClassList("sorolla-snippet");

            var titleBar = new VisualElement();
            titleBar.AddToClassList("sorolla-snippet-titlebar");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("sorolla-snippet-title");
            titleBar.Add(titleLabel);

            var copyButton = new Button(() => GUIUtility.systemCopyBuffer = code) { text = "Copy" };
            copyButton.AddToClassList("sorolla-button-small");
            titleBar.Add(copyButton);

            card.Add(titleBar);

            var body = new Label(code);
            body.AddToClassList("sorolla-snippet-body");
            card.Add(body);

            return card;
        }
    }
}
