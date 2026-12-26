namespace FASTNVROM.Models;

/// <summary>
/// Full hardware & registry audit snapshot for the installed NVIDIA GPU,
/// matching the M1000M romOverride workflow.
/// </summary>
public sealed class GpuAuditInfo
{
    public bool Found { get; init; }
    public string Name { get; init; } = "No NVIDIA GPU detected";
    public string PnpDeviceId { get; init; } = string.Empty;
    public string DriverVersion { get; init; } = string.Empty;
    public string VbiosVersion { get; init; } = string.Empty;
    public string ClocksSummary { get; init; } = string.Empty;
    public string Status { get; init; } = "Unknown";
    public string RegistrySubKey { get; init; } = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000";
    public string FullRegistryKey => $@"HKEY_LOCAL_MACHINE\{RegistrySubKey}";
    public List<string> ActiveOverrides { get; init; } = [];
    public bool? FastStartupEnabled { get; init; }

    public string OverridesSummary => ActiveOverrides.Count switch
    {
        0 => "None active",
        1 => $"1 active ({ActiveOverrides[0]})",
        _ => $"{ActiveOverrides.Count} active ({ActiveOverrides[0]}..{ActiveOverrides[^1]})"
    };

    public string OverridesListDisplay => ActiveOverrides.Count == 0
        ? "No romOverride* values are currently present in this adapter's registry key."
        : string.Join(", ", ActiveOverrides);

    public string FastStartupLabel => FastStartupEnabled switch
    {
        true => "Fast Startup: Enabled (disable for reliable cold romOverride reload)",
        false => "Fast Startup: Disabled (recommended)",
        null => "Fast Startup: Unknown"
    };

    public string VbiosVersionDisplay => string.IsNullOrWhiteSpace(VbiosVersion) ? "N/A" : VbiosVersion;
    public string DriverVersionDisplay => string.IsNullOrWhiteSpace(DriverVersion) ? "N/A" : DriverVersion;
    public string ClocksSummaryDisplay => string.IsNullOrWhiteSpace(ClocksSummary) ? "nvidia-smi unavailable" : ClocksSummary;
    public string PnpDeviceIdDisplay => string.IsNullOrWhiteSpace(PnpDeviceId) ? "No PCI device ID detected" : PnpDeviceId;
}
