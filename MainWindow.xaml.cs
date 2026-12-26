using FASTNVROM.Pages;
using FASTNVROM.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace FASTNVROM;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; } = App.ViewModel;

    public FrameworkElement? BackdropHost => Content as FrameworkElement;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.Resize(new Windows.Graphics.SizeInt32(980, 680));
        ContentFrame.Navigate(typeof(OverviewPage), null, new EntranceNavigationTransitionInfo());

        Activated += MainWindow_FirstActivated;
    }

    private bool _initialized;

    private async void MainWindow_FirstActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_initialized) return;
        _initialized = true;
        await ViewModel.RefreshAuditAsync();
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item) return;

        Type pageType = item.Tag?.ToString() switch
        {
            "patcher" => typeof(PatcherPage),
            _ => typeof(OverviewPage)
        };

        if (ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType, null, new DrillInNavigationTransitionInfo());
        }
    }

    public void NavigateToPatcher()
    {
        NavView.SelectedItem = NavView.MenuItems[1];
    }
}
