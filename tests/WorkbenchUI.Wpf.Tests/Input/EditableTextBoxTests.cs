using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
}
