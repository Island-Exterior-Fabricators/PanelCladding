using System.Windows;
using System.Windows.Controls;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.UI;

public interface ISameTypeApplyPrompt
{
    PanelSameTypeApplyChoice Confirm(Window owner, PanelSameTypeApplyPlan plan, string message);
}

internal sealed class SameTypeApplyPrompt : ISameTypeApplyPrompt
{
    public PanelSameTypeApplyChoice Confirm(Window owner, PanelSameTypeApplyPlan plan, string message)
    {
        PanelSameTypeApplyChoice accept = plan.Blocked
            ? PanelSameTypeApplyChoice.SaveThisPanelOnly
            : PanelSameTypeApplyChoice.SaveAndApply;
        PanelSameTypeApplyChoice choice = PanelSameTypeApplyChoice.Cancel;
        var dialog = new Window
        {
            Owner = owner,
            Title = plan.Blocked ? "Batch apply not possible" : "Apply to same type?",
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            FontFamily = owner.FontFamily,
            FontSize = 13
        };
        var acceptButton = new Button
        {
            Content = plan.Blocked ? "Save this panel only" : "Save and apply",
            MinWidth = 140,
            Padding = new Thickness(12, 5, 12, 5),
            IsDefault = !plan.Blocked
        };
        var cancelButton = new Button
        {
            Content = "Cancel",
            MinWidth = 90,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(8, 0, 0, 0),
            IsCancel = true,
            IsDefault = plan.Blocked
        };
        acceptButton.Click += (_, _) =>
        {
            choice = accept;
            dialog.DialogResult = true;
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0)
        };
        buttons.Children.Add(acceptButton);
        buttons.Children.Add(cancelButton);
        var content = new StackPanel { Margin = new Thickness(20), MaxWidth = 460 };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(buttons);
        dialog.Content = content;
        dialog.ShowDialog();
        return choice;
    }
}
