using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Input;

public class EditableTextBoxTests
{
    [Fact]
    public void BeginCommitCancel_FlowRestoresOrCommitsAndRaisesEvents()
    {
        StaTestRunner.Run(() =>
        {
            var box = new EditableTextBox { Text = "Initial" };
            var committed = 0;
            var cancelled = 0;
            box.TextCommitted += (_, _) => committed++;
            box.EditCancelled += (_, _) => cancelled++;

            box.BeginEdit();
            Assert.True(box.IsEditing);

            box.Text = "Unsaved";
            box.CancelEdit();
            Assert.False(box.IsEditing);
            Assert.Equal("Initial", box.Text);
            Assert.Equal(1, cancelled);
            Assert.Equal(0, committed);

            box.BeginEdit();
            box.Text = "CommittedValue";
            box.CommitEdit();
            Assert.False(box.IsEditing);
            Assert.Equal("CommittedValue", box.Text);
            Assert.Equal(1, committed);
        });
    }

    [Fact]
    public void IsReadOnly_PreventsEditingAndCancelsActiveEdit()
    {
        StaTestRunner.Run(() =>
        {
            var box = new EditableTextBox
            {
                Text = "Locked",
                IsReadOnly = true,
            };

            box.BeginEdit();
            Assert.False(box.IsEditing);

            box.IsReadOnly = false;
            box.BeginEdit();
            Assert.True(box.IsEditing);
            box.Text = "Modified";

            box.IsReadOnly = true;
            Assert.False(box.IsEditing);
            Assert.Equal("Locked", box.Text);
        });
    }

    [Fact]
    public void Template_ResolvesTextBoxAndActionButtons()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var box = new EditableTextBox();
                box.BeginInit();
                box.EndInit();
                box.Measure(new Size(320, 32));
                box.Arrange(new Rect(0, 0, 320, 32));
                box.UpdateLayout();

                Assert.NotNull(box.Template);
                Assert.IsType<TextBox>(box.Template.FindName("PART_TextBox", box));
                Assert.IsAssignableFrom<ButtonBase>(box.Template.FindName("PART_EditButton", box));
                Assert.IsAssignableFrom<ButtonBase>(box.Template.FindName("PART_CommitButton", box));
                Assert.IsAssignableFrom<ButtonBase>(box.Template.FindName("PART_CancelButton", box));
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void EditingDraft_DoesNotMutateBoundTextUntilCommit_AndPreservesNullOnCancel()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var box = new EditableTextBox();
                box.SetValue(EditableTextBox.TextProperty, null);
                box.BeginInit();
                box.EndInit();
                box.Measure(new Size(320, 32));
                box.Arrange(new Rect(0, 0, 320, 32));
                box.UpdateLayout();

                box.BeginEdit();
                var tb = Assert.IsType<TextBox>(box.Template.FindName("PART_TextBox", box));
                tb.Text = "DraftBeforeCommit";

                // Bound Text must NOT change while editing before commit!
                Assert.Null(box.Text);

                box.CancelEdit();
                Assert.Null(box.Text);
                Assert.False(box.IsEditing);

                box.BeginEdit();
                tb.Text = "FinalCommitted";
                box.CommitEdit();
                Assert.Equal("FinalCommitted", box.Text);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void LostKeyboardFocusToContentElement_AndIsEnabledFalse_DoNotCrashAndCancelEdit()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var box = new EditableTextBox { Text = "Start", CommitOnLostFocus = true, IsEditing = true };
                box.BeginInit();
                box.EndInit();
                box.Measure(new Size(320, 32));
                box.Arrange(new Rect(0, 0, 320, 32));
                box.UpdateLayout();

                var tb = Assert.IsType<TextBox>(box.Template.FindName("PART_TextBox", box));
                Assert.Equal("Start", tb.Text);

                // Simulate LostKeyboardFocus to a Hyperlink (ContentElement, not Visual) — must NOT throw.
                var link = new Hyperlink(new Run("Help"));
                tb.Text = "Edited";
                tb.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, tb, link)
                {
                    RoutedEvent = UIElement.LostKeyboardFocusEvent,
                });
                Assert.Equal("Edited", box.Text);
                Assert.False(box.IsEditing);

                // IsEnabled = false cancels active editing and blocks BeginEdit.
                box.BeginEdit();
                Assert.True(box.IsEditing);
                tb.Text = "WillBeCancelled";
                box.IsEnabled = false;
                Assert.False(box.IsEditing);
                Assert.Equal("Edited", box.Text);

                box.BeginEdit();
                Assert.False(box.IsEditing);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }
}
