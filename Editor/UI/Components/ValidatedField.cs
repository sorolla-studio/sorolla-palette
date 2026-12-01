using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    static class ValidatedField
    {
        internal enum State
        {
            None,
            Valid,
            Required,
            Invalid,
        }

        internal static VisualElement Create(string label, string value, State state, string message = null)
        {
            var container = new VisualElement();
            container.AddToClassList("sorolla-field");

            var textField = new TextField { value = value };
            var refs = BuildRow(container, label, textField);
            ApplyState(refs, state, message);
            return container;
        }

        internal static VisualElement CreateBound(SerializedProperty property, string label, Func<string, (State state, string message)> evaluate)
        {
            var container = new VisualElement();
            container.AddToClassList("sorolla-field");

            var textField = new TextField();
            textField.BindProperty(property);
            var refs = BuildRow(container, label, textField);

            (State state, string message) = evaluate(property.stringValue);
            ApplyState(refs, state, message);

            textField.RegisterValueChangedCallback(evt =>
            {
                (State newState, string newMessage) = evaluate(evt.newValue);
                ApplyState(refs, newState, newMessage);
            });

            return container;
        }

        struct RowRefs
        {
            internal TextField Field;
            internal Label Icon;
            internal Label Message;
        }

        static RowRefs BuildRow(VisualElement container, string label, TextField textField)
        {
            var row = new VisualElement();
            row.AddToClassList("sorolla-field-row");

            var labelElement = new Label(label);
            labelElement.AddToClassList("sorolla-field-label");
            row.Add(labelElement);

            textField.AddToClassList("sorolla-field-input");
            row.Add(textField);

            var icon = new Label();
            icon.AddToClassList("sorolla-field-icon");
            row.Add(icon);

            container.Add(row);

            var message = new Label();
            message.AddToClassList("sorolla-field-message");
            message.style.display = DisplayStyle.None;
            container.Add(message);

            return new RowRefs { Field = textField, Icon = icon, Message = message };
        }

        static void ApplyState(RowRefs refs, State state, string message)
        {
            string stateClass = ClassFor(state);

            SetStateClass(refs.Field, stateClass);
            SetStateClass(refs.Icon, stateClass);
            refs.Icon.text = IconFor(state);

            SetStateClass(refs.Message, stateClass);
            if (string.IsNullOrEmpty(message))
            {
                refs.Message.text = string.Empty;
                refs.Message.style.display = DisplayStyle.None;
            }
            else
            {
                refs.Message.text = message;
                refs.Message.style.display = DisplayStyle.Flex;
            }
        }

        static void SetStateClass(VisualElement element, string stateClass)
        {
            element.RemoveFromClassList("sorolla-field-valid");
            element.RemoveFromClassList("sorolla-field-invalid");
            element.RemoveFromClassList("sorolla-field-required");
            if (!string.IsNullOrEmpty(stateClass))
                element.AddToClassList(stateClass);
        }

        static string IconFor(State state)
        {
            switch (state)
            {
                case State.Valid: return "✓";
                case State.Invalid: return "✕";
                case State.Required: return "•";
                default: return string.Empty;
            }
        }

        static string ClassFor(State state)
        {
            switch (state)
            {
                case State.Valid: return "sorolla-field-valid";
                case State.Invalid: return "sorolla-field-invalid";
                case State.Required: return "sorolla-field-required";
                default: return string.Empty;
            }
        }
    }
}
