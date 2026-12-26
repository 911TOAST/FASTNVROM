using FASTNVROM.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FASTNVROM.Pages;

public sealed partial class PatcherPage : Page
{
    public MainViewModel ViewModel { get; } = App.ViewModel;

    public PatcherPage()
    {
        InitializeComponent();
    }

    private async void PickStockButton_Click(object sender, RoutedEventArgs e)
    {
        string? path = await PickRomFileAsync();
        if (path is not null)
            await ViewModel.LoadStockRomAsync(path);
    }

    private async void PickModdedButton_Click(object sender, RoutedEventArgs e)
    {
        string? path = await PickRomFileAsync();
        if (path is not null)
            await ViewModel.LoadModdedRomAsync(path);
    }

    private async void DumpStockButton_Click(object sender, RoutedEventArgs e)
    {
        string outDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FASTNVROM",
            "dumps");
        await ViewModel.DumpStockRomAsync(outDir);
    }

    private async void SaveRegButton_Click(object sender, RoutedEventArgs e)
    {
        string? folder = await PickFolderAsync();
        if (folder is not null)
            await ViewModel.SaveRegFilesAsync(folder);
    }

    private async void ApplyPatchButton_Click(object sender, RoutedEventArgs e)
    {
        string outDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FASTNVROM",
            "patches");
        await ViewModel.ApplyPatchToRegistryAsync(outDir);
    }

    private async void RemoveOverridesButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.ClearActiveOverridesAsync();
    }

    private static async Task<string?> PickRomFileAsync()
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.ComputerFolder
        };
        picker.FileTypeFilter.Add(".rom");
        picker.FileTypeFilter.Add(".bin");

        var hwnd = WindowNative.GetWindowHandle(App.MainWindowInstance!);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    private static async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.ComputerFolder
        };
        picker.FileTypeFilter.Add("*");

        var hwnd = WindowNative.GetWindowHandle(App.MainWindowInstance!);
        InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }
}
