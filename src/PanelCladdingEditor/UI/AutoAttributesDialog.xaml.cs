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
    private readonly PanelCladdingOutputSettings _initialOutputs;

    public AutoAttributesDialog(PanelCladdingAutoAttributeSettings settings)
        : this(settings, PanelCladdingOutputSettings.Off)
    {
    }

    public AutoAttributesDialog(PanelCladdingAutoAttributeSettings settings, PanelCladdingOutputSettings outputs)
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
        _initialOutputs = outputs ?? PanelCladdingOutputSettings.Off;
        NamingConventionSyncBox = OutputBox(
            PanelCladdingOutputSettings.NamingConventionSyncTitle,
            "Writes CW_1.08_FRAME_CONFIG and, on main-model saves, the naming convention sheet",
            _initialOutputs.NamingConventionSync,
            PanelCladdingOutputSettings.NamingConventionSyncWarning);
        CladdingCellKeysBox = OutputBox(
            PanelCladdingOutputSettings.CladdingCellKeysTitle,
            "Writes the CW_4.<cc>_CLADDING_<c><R> keys from UD_CLADDING_LOGIC",
            _initialOutputs.CladdingCellKeys,
            PanelCladdingOutputSettings.CladdingCellKeysWarning);
        PreviewKeyDown += OnPreviewKeyDown;
        Settings = settings;
        Outputs = _initialOutputs;
    }

    public PanelCladdingAutoAttributeSettings Settings { get; private set; }

    public PanelCladdingOutputSettings Outputs { get; private set; }

    public IReadOnlyDictionary<string, CheckBox> KeyBoxes => _boxes;

    public CheckBox NamingConventionSyncBox { get; }

    public CheckBox CladdingCellKeysBox { get; }

    public Func<string, string, bool> ConfirmTakeOver { get; set; } = (title, warning) =>
        MessageBox.Show(warning, title, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) ==
        MessageBoxResult.OK;

    private CheckBox OutputBox(string title, string description, bool on, string warning)
    {
        var box = new CheckBox
        {
            IsChecked = on,
            Margin = new Thickness(0, 0, 0, 10),
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = Label(title, description)
        };
        box.Checked += (_, _) =>
        {
            if (on || ConfirmTakeOver(title, warning)) return;
            box.IsChecked = false;
        };
        OutputList.Children.Add(box);
        return box;
    }

    private static StackPanel Label(string key) =>
        Label(key, Descriptions.TryGetValue(key, out string? description) ? description : string.Empty);

    private static StackPanel Label(string title, string description)
    {
        var label = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        label.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold });
        label.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x80, 0x87))
        });
        return label;
    }

    public PanelCladdingAutoAttributeSettings Choice() =>
        PanelCladdingAutoAttributeSettings.FromEnabled(
            _boxes.Where(item => item.Value.IsChecked == true).Select(item => item.Key));

    public PanelCladdingOutputSettings OutputChoice() =>
        new(NamingConventionSyncBox.IsChecked == true, CladdingCellKeysBox.IsChecked == true);

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        Settings = Choice();
        Outputs = OutputChoice();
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
