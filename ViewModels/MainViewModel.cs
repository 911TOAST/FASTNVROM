using System.Collections.ObjectModel;
using FASTNVROM.Models;
using FASTNVROM.Services;
using Microsoft.UI.Xaml.Controls;

namespace FASTNVROM.ViewModels;

/// <summary>
/// Shared state for the WinUI 3 Overview (GPU Audit) and Patcher (romOverride) pages.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly GpuAuditService _auditService = new();
    private readonly RomDumpService _dumpService = new();
    private readonly RomPatchService _patchService = new();

    private GpuAuditInfo _audit = new();
    private RomFileInfo? _stockRom;
    private RomFileInfo? _moddedRom;
    private RomPatchBuildResult? _lastPatch;
    private string _vbiosVersionOverride = "82.07.a9.00.01";
    private bool _isBusy;
    private string _infoTitle = "Ready";
    private string _infoMessage = "Run an audit or load your stock and modded VBIOS files to build a romOverride patch.";
    private InfoBarSeverity _infoSeverity = InfoBarSeverity.Informational;

    public ObservableCollection<RomOverrideChunk> Chunks { get; } = [];

    public GpuAuditInfo Audit
    {
        get => _audit;
        private set
        {
            if (SetProperty(ref _audit, value))
            {
                OnPropertyChanged(nameof(HasActiveOverrides));
                OnPropertyChanged(nameof(NvflashAvailable));
            }
        }
    }

    public RomFileInfo? StockRom
    {
        get => _stockRom;
        private set
        {
            if (SetProperty(ref _stockRom, value))
            {
                OnPropertyChanged(nameof(HasStockRom));
                OnPropertyChanged(nameof(CanBuildPatch));
                TryBuildPatch();
            }
        }
    }

    public RomFileInfo? ModdedRom
    {
        get => _moddedRom;
        private set
        {
            if (SetProperty(ref _moddedRom, value))
            {
                OnPropertyChanged(nameof(HasModdedRom));
                OnPropertyChanged(nameof(CanBuildPatch));
                TryBuildPatch();
            }
        }
    }

    public RomPatchBuildResult? LastPatch
    {
        get => _lastPatch;
        private set
        {
            if (SetProperty(ref _lastPatch, value))
            {
                OnPropertyChanged(nameof(HasValidPatch));
            }
        }
    }

    public string VbiosVersionOverride
    {
        get => _vbiosVersionOverride;
        set
        {
            if (SetProperty(ref _vbiosVersionOverride, value))
                TryBuildPatch();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string InfoTitle
    {
        get => _infoTitle;
        private set => SetProperty(ref _infoTitle, value);
    }

    public string InfoMessage
    {
        get => _infoMessage;
        private set => SetProperty(ref _infoMessage, value);
    }

    public InfoBarSeverity InfoSeverity
    {
        get => _infoSeverity;
        private set => SetProperty(ref _infoSeverity, value);
    }

    public bool HasActiveOverrides => Audit.ActiveOverrides.Count > 0;
    public bool NvflashAvailable => _dumpService.FindNvflash() is not null;
    public bool HasStockRom => StockRom is { IsValid: true };
    public bool HasModdedRom => ModdedRom is { IsValid: true };
    public bool CanBuildPatch => HasStockRom && HasModdedRom;
    public bool HasValidPatch => LastPatch is { Success: true };

    public async Task RefreshAuditAsync()
    {
        IsBusy = true;
        try
        {
            Audit = await _auditService.RunAuditAsync();
            if (!string.IsNullOrWhiteSpace(Audit.VbiosVersion))
            {
                VbiosVersionOverride = Audit.VbiosVersion;
            }

            if (Audit.Found)
                SetInfo("GPU detected", $"{Audit.Name} · {Audit.OverridesSummary}", InfoBarSeverity.Success);
            else
                SetInfo("No NVIDIA GPU detected", "You can still load stock and modded ROM files on the Patcher page.", InfoBarSeverity.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DumpStockRomAsync(string outputDir)
    {
        IsBusy = true;
        try
        {
            var outcome = await _dumpService.DumpWithNvflashAsync(outputDir, Audit.Name);
            if (outcome.Success && !string.IsNullOrWhiteSpace(outcome.FilePath))
            {
                await LoadStockRomAsync(outcome.FilePath);
            }
            else
            {
                SetInfo("Auto-dump unavailable", outcome.Message, InfoBarSeverity.Warning);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoadStockRomAsync(string filePath)
    {
        IsBusy = true;
        try
        {
            var rom = await _dumpService.LoadAndValidateAsync(filePath);
            StockRom = rom;
            if (rom.IsValid)
                SetInfo("Stock ROM loaded", $"{rom.FileName} · {rom.FormattedSize} · Checksum {rom.ChecksumDisplay}", InfoBarSeverity.Success);
            else
                SetInfo("Invalid stock ROM", rom.ErrorMessage ?? "Could not validate file.", InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoadModdedRomAsync(string filePath)
    {
        IsBusy = true;
        try
        {
            var rom = await _dumpService.LoadAndValidateAsync(filePath);
            ModdedRom = rom;
            if (rom.IsValid)
                SetInfo("Modded ROM loaded", $"{rom.FileName} · {rom.FormattedSize} · Checksum {rom.ChecksumDisplay}", InfoBarSeverity.Success);
            else
                SetInfo("Invalid modded ROM", rom.ErrorMessage ?? "Could not validate file.", InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void TryBuildPatch()
    {
        Chunks.Clear();
        if (StockRom is not { IsValid: true } stock || ModdedRom is not { IsValid: true } modded)
        {
            LastPatch = null;
            return;
        }

        var patch = _patchService.BuildPatch(stock, modded, Audit.FullRegistryKey, VbiosVersionOverride);
        LastPatch = patch;
        foreach (var chunk in patch.Chunks)
            Chunks.Add(chunk);

        SetInfo(
            patch.Success ? "Patch ready" : "Patch error",
            patch.Message,
            patch.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    public async Task SaveRegFilesAsync(string folderPath)
    {
        if (LastPatch is not { Success: true } patch) return;

        IsBusy = true;
        try
        {
            var (applyPath, removePath) = await _patchService.SaveRegFilesAsync(folderPath, patch);
            SetInfo(
                "Saved .reg files",
                $"Wrote {System.IO.Path.GetFileName(applyPath)} and {System.IO.Path.GetFileName(removePath)}.",
                InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            SetInfo("Save failed", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ApplyPatchToRegistryAsync(string outputFolder)
    {
        if (LastPatch is not { Success: true } patch) return;

        IsBusy = true;
        try
        {
            // Clear existing romOverride* values first, matching apply_romoverride_bat (2).bat
            if (Audit.ActiveOverrides.Count > 0)
            {
                await _patchService.ClearAllRomOverridesElevatedAsync(Audit.FullRegistryKey, Audit.ActiveOverrides);
            }

            var (applyPath, _) = await _patchService.SaveRegFilesAsync(outputFolder, patch);
            var (ok, msg) = await _patchService.ImportRegElevatedAsync(applyPath);
            await RefreshAuditAsync();
            SetInfo(ok ? "romOverride applied" : "Apply failed", msg, ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ClearActiveOverridesAsync()
    {
        IsBusy = true;
        try
        {
            var (ok, msg) = await _patchService.ClearAllRomOverridesElevatedAsync(Audit.FullRegistryKey, Audit.ActiveOverrides);
            await RefreshAuditAsync();
            SetInfo(ok ? "Overrides removed" : "Removal failed", msg, ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void SetInfo(string title, string message, InfoBarSeverity severity)
    {
        InfoTitle = title;
        InfoMessage = message;
        InfoSeverity = severity;
    }
}
