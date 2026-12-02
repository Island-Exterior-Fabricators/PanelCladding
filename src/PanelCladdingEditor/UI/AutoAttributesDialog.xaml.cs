using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PanelCladdingEditor.Application.Services.PanelCladding;

namespace PanelCladdingEditor.UI;

public partial class AutoAttributesDialog : Window
{
    private static readonly IReadOnlyDictionary<string, string> Descriptions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [PanelCladdingKeyService.UnitDimensionKey] = "Width x height",
            [PanelCladdingKeyService.UnitWidthKey] = "Width in model units",
            [PanelCladdingKeyService.UnitHeightKey] = "Height in model units",
            [PanelCladdingKeyService.UnitAreaKey] = "Surface area in square feet",
            [PanelCladdingKeyService.UnitWeightKey] = "CW_6.01_PSF x area, off by default",
            [PanelCladdingKeyService.PlaneKey] = "Panel frame, always on: every command reads it"
        };

    private readonly Dictionary<string, CheckBox> _boxes = new(StringComparer.OrdinalIgnoreCase);

    public AutoAttributesDialog(PanelCladdingAutoAttributeSettings settings)
    {
        InitializeComponent();
        foreach (string key in PanelCladdingAutoAttributeService.Keys)
        {
            bool alwaysOn = settings.IsAlwaysOn(key);
            var box = new CheckBox
            {
                IsChecked = settings.IsEnabled(key),
                IsEnabled = !alwaysOn,
                Margin = new Thickness(0, 0, 0, 10),
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = Label(key)
            };
            KeyList.Children.Add(box);
            if (!alwaysOn)
            {
                _boxes[key] = box;
            }
        }
        PreviewKeyDown += OnPreviewKeyDown;
        Settings = settings;
    }

    public PanelCladdingAutoAttributeSettings Settings { get; private set; }

    public IReadOnlyDictionary<string, CheckBox> KeyBoxes => _boxes;

    private static StackPanel Label(string key)
    {
        var label = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        label.Children.Add(new TextBlock { Text = key, FontSize = 13, FontWeight = FontWeights.SemiBold });
        label.Children.Add(new TextBlock
        {
            Text = Descriptions.TryGetValue(key, out string? description) ? description : string.Empty,
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x80, 0x87))
        });
        return label;
    }

    public PanelCladdingAutoAttributeSettings Choice() =>
        PanelCladdingAutoAttributeSettings.FromEnabled(
            _boxes.Where(item => item.Value.IsChecked == true).Select(item => item.Key));

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        Settings = Choice();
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
