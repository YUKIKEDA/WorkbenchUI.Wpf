using System.Windows;
using System.Windows.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class EditableTextBoxPage : UserControl
{
    public EditableTextBoxPage()
    {
        InitializeComponent();

        BasicExample.Xaml = """
            <wb:EditableTextBox Text="Structural_WingRib_Rev04"
                                Placeholder="Enter load case name..."
                                TextCommitted="CaseNameBox_TextCommitted"
                                EditCancelled="CaseNameBox_EditCancelled" />
            """;

        BasicExample.CSharp = """
            CaseNameBox.BeginEdit();
            // ... user edits or calls CommitEdit() / CancelEdit()
            """;

        StatesExample.Xaml = """
            <wb:EditableTextBox Placeholder="Click pencil to assign solver tag..." />
            <wb:EditableTextBox Text="Locked baseline configuration" IsReadOnly="True" />
            """;
    }

    private void CaseNameBox_TextCommitted(object sender, RoutedEventArgs e)
    {
        EventLogText.Text = $"Committed: \"{CaseNameBox.Text}\"";
    }

    private void CaseNameBox_EditCancelled(object sender, RoutedEventArgs e)
    {
        EventLogText.Text = $"Cancelled edit — kept \"{CaseNameBox.Text}\"";
    }
}
