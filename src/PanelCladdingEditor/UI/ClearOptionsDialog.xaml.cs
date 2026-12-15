using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PanelCladdingEditor.Application.Services.PanelCladding;

namespace PanelCladdingEditor.UI;

public partial class ClearOptionsDialog : Window
{
    public ClearOptionsDialog()
        : this(PanelCladdingClearOptions.Default)
    {
    }

    public ClearOptionsDialog(PanelCladdingClearOptions initial)
    {
        InitializeComponent();
        PanelCladdingClearOptions start = (initial ?? PanelCladdingClearOptions.Default).Effective;
        UserDefinedValuesBox = OptionBox(
            PanelCladdingClearOptions.UserDefinedValuesTitle,
            PanelCladdingClearOptions.UserDefinedValuesDescription,
            start.UserDefinedValues);
        OffsetsBox = OptionBox(
            PanelCladdingClearOptions.OffsetsTitle,
            PanelCladdingClearOptions.OffsetsDescription,
            start.Offsets);
        LockNoteText.Text = PanelCladdingClearOptions.LockNote;
        OffsetsBox.Checked += (_, _) => ApplyLock();
        OffsetsBox.Unchecked += (_, _) => ApplyLock();
        ApplyLock();
        PreviewKeyDown += OnPreviewKeyDown;
        Options = start;
    }

    public CheckBox UserDefinedValuesBox { get; }

    public CheckBox OffsetsBox { get; }

    public TextBlock LockNote => LockNoteText;

    public PanelCladdingClearOptions Options { get; private set; }

    public PanelCladdingClearOptions Choice() =>
        new PanelCladdingClearOptions(UserDefinedValuesBox.IsChecked == true, OffsetsBox.IsChecked == true).Effective;

    private void ApplyLock()
    {
        bool locked = OffsetsBox.IsChecked == true;
        if (locked)
        {
            UserDefinedValuesBox.IsChecked = true;
        }
        UserDefinedValuesBox.IsEnabled = !locked;
        LockNoteText.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
    }

    private CheckBox OptionBox(string title, string description, bool on)
    {
        var label = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        label.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold });
        label.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x80, 0x87))
        });
        var box = new CheckBox
        {
            IsChecked = on,
            Margin = new Thickness(0, 0, 0, 10),
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = label
        };
        OptionList.Children.Add(box);
        return box;
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        Options = Choice();
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }
}
