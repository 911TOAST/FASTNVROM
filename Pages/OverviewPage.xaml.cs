using FASTNVROM.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FASTNVROM.Pages;

public sealed partial class OverviewPage : Page
{
    public MainViewModel ViewModel { get; } = App.ViewModel;

    public OverviewPage()
    {
        InitializeComponent();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.RefreshAuditAsync();
    }

    private void OpenPatcherButton_Click(object sender, RoutedEventArgs e)
    {
        App.MainWindowInstance?.NavigateToPatcher();
    }

    private async void ClearOverridesButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.ClearActiveOverridesAsync();
    }
}
