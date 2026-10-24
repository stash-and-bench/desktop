using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

public sealed partial class SettingsPage : UserControl
{
    private SettingsViewModel? _settings;
    private bool _attached;

    public SettingsPage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ObserveSettings();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        ObserveSettings();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        ObserveSettings();
        base.OnDetachedFromVisualTree(e);
    }

    private void ObserveSettings()
    {
        if (_settings is not null) _settings.PropertyChanged -= OnSettingsChanged;
        _settings = _attached ? DataContext as SettingsViewModel : null;
        if (_settings is not null)
        {
            _settings.PropertyChanged += OnSettingsChanged;
            FocusRequestedSection();
        }
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.RequestedSection)) FocusRequestedSection();
    }

    private void FocusRequestedSection()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_attached) return;
            Control? target = _settings?.RequestedSection switch
            {
                SettingsSection.Themes => ThemeSelector,
                SettingsSection.LocalCurrency => LocalCurrencySelector,
                SettingsSection.PreferenceStorage => PreferenceStorageSection,
                _ => null
            };
            target?.BringIntoView();
            target?.Focus();
        }, DispatcherPriority.Loaded);
    }
}
