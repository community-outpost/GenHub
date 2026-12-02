using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using GenHub.Features.GameProfiles.ViewModels;

namespace GenHub.Features.GameProfiles.Views;

/// <summary>
/// Shows the Add Content dialog over a profile settings surface, dimming the content behind it.
/// </summary>
public partial class AddContentDialogOverlay : UserControl
{
    private IInputElement? _focusBeforeOpen;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddContentDialogOverlay"/> class.
    /// </summary>
    public AddContentDialogOverlay()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnOverlayKeyDown);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsVisibleProperty)
        {
            return;
        }

        var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
        if (change.GetNewValue<bool>())
        {
            _focusBeforeOpen = focusManager?.GetFocusedElement();
            Dispatcher.UIThread.Post(() => this.FindControl<AddLocalContentView>("DialogContent")?.FocusFirstField(), DispatcherPriority.Loaded);
        }
        else
        {
            _focusBeforeOpen?.Focus();
            _focusBeforeOpen = null;
        }
    }

    private void OnOverlayKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !e.Handled && DataContext is GameProfileSettingsViewModel { AddContentDialog: { } dialog })
        {
            dialog.CancelCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
