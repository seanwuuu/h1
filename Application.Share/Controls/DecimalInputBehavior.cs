using Microsoft.Xaml.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Share.Controls
{
    public class DecimalInputBehavior : Behavior<TextBox>
    {
        protected override void OnAttached()
        {
            AssociatedObject.PreviewTextInput += OnPreviewTextInput;
            DataObject.AddPastingHandler(AssociatedObject, OnPaste);
        }

        protected override void OnDetaching()
        {
            AssociatedObject.PreviewTextInput -= OnPreviewTextInput;
            DataObject.RemovePastingHandler(AssociatedObject, OnPaste);
        }

        private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !IsValidInput(e.Text);
        }

        private void OnPaste(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(typeof(string)))
            {
                string text = (string)e.DataObject.GetData(typeof(string));
                if (!IsValidInput(text))
                    e.CancelCommand();
            }
        }

        private bool IsValidInput(string input)
        {
            var textBox = AssociatedObject;
            string newText = textBox.Text.Remove(textBox.SelectionStart, textBox.SelectionLength) + input;

            if (string.IsNullOrEmpty(newText))
                return true;

            return System.Text.RegularExpressions.Regex.IsMatch(newText, @"^\d+(\.\d*)?$");
        }
    }
}
