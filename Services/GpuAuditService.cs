using System.Diagnostics;
using System.Management;
using FASTNVROM.Models;
using Microsoft.Win32;

namespace FASTNVROM.Services;

/// <summary>
/// Audits the installed NVIDIA GPU via WMI, nvidia-smi, and the display adapter registry key
/// (checking active romOverride* values and Windows Fast Startup state).
/// </summary>
public sealed class GpuAuditService
{
    private const string DisplayClassPath = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private const string PowerSessionPath = @"SYSTEM\CurrentControlSet\Control\Session Manager\Power";

    public Task<GpuAuditInfo> RunAuditAsync(CancellationToken cancellationToken = default) =>
        Task.Run(async () =>
        {
            var (wmiFound, wmiName, pnpId, wmiDriver, status) = QueryWmi();
            var (smiName, smiVbios, smiDriver, smiClocks) = await QueryNvidiaSmiAsync(cancellationToken).ConfigureAwait(false);
            var (subKey, activeOverrides, regDriver) = FindGpuRegistryKeyAndOverrides();
            bool? fastStartup = ReadFastStartupEnabled();

            bool found = wmiFound || !string.IsNullOrWhiteSpace(smiName);
            return new GpuAuditInfo
            {
                Found = found,
                Name = !string.IsNullOrWhiteSpace(wmiName) ? wmiName : (smiName ?? "No NVIDIA GPU detected"),
                PnpDeviceId = pnpId,
                DriverVersion = !string.IsNullOrWhiteSpace(regDriver) ? regDriver : (!string.IsNullOrWhiteSpace(wmiDriver) ? wmiDriver : smiDriver),
                VbiosVersion = smiVbios,
                ClocksSummary = smiClocks,
                Status = status,
                RegistrySubKey = subKey,
                ActiveOverrides = activeOverrides,
                FastStartupEnabled = fastStartup
            };
        }, cancellationToken);

    private static (bool Found, string Name, string PnpId, string Driver, string Status) QueryWmi()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, PNPDeviceID, DriverVersion, Status, AdapterCompatibility FROM Win32_VideoController");

            foreach (var obj in searcher.Get().Cast<ManagementObject>())
            {
                string name = obj["Name"]?.ToString() ?? string.Empty;
                string pnpId = obj["PNPDeviceID"]?.ToString() ?? string.Empty;
                string compat = obj["AdapterCompatibility"]?.ToString() ?? string.Empty;

                if (pnpId.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
                    || compat.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
                {
                    return (
                        true,
                        name,
                        pnpId,
                        obj["DriverVersion"]?.ToString() ?? string.Empty,
                        obj["Status"]?.ToString() ?? "OK");
                }
            }
        }
        catch { }

        return (false, string.Empty, string.Empty, string.Empty, "Unavailable");
    }

    private static async Task<(string Name, string Vbios, string Driver, string Clocks)> QueryNvidiaSmiAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "nvidia-smi",
                Arguments = "--query-gpu=name,vbios_version,driver_version,clocks.max.gr,clocks.max.mem --format=csv,noheader",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process is null) return (string.Empty, string.Empty, string.Empty, string.Empty);

            string stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(stdout))
                return (string.Empty, string.Empty, string.Empty, string.Empty);

            string line = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            string[] parts = line.Split(',', StringSplitOptions.TrimEntries);

            string clocks = parts.Length >= 5 ? $"Max Core {parts[3]} · Max Mem {parts[4]}" : string.Empty;
            return (
                parts.Length > 0 ? parts[0] : string.Empty,
                parts.Length > 1 ? parts[1] : string.Empty,
                parts.Length > 2 ? parts[2] : string.Empty,
                clocks);
        }
        catch
        {
            return (string.Empty, string.Empty, string.Empty, string.Empty);
        }
    }

    private static (string SubKey, List<string> Overrides, string DriverVer) FindGpuRegistryKeyAndOverrides()
    {
        string fallback = $@"{DisplayClassPath}\0000";
        try
        {
            using var classKey = Registry.LocalMachine.OpenSubKey(DisplayClassPath);
            if (classKey is null) return (fallback, [], string.Empty);

            foreach (string childName in classKey.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)).OrderBy(n => n))
            {
                using var child = classKey.OpenSubKey(childName);
                if (child is null) continue;

                string matchingId = child.GetValue("MatchingDeviceId")?.ToString() ?? string.Empty;
                string provider = child.GetValue("ProviderName")?.ToString() ?? string.Empty;
                if (!matchingId.Contains("ven_10de", StringComparison.OrdinalIgnoreCase) &&
                    !provider.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string driverVer = child.GetValue("DriverVersion")?.ToString() ?? string.Empty;
                var overrides = child.GetValueNames()
                    .Where(v => v.StartsWith("romOverride", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return ($@"{DisplayClassPath}\{childName}", overrides, driverVer);
            }
        }
        catch { }

        return (fallback, [], string.Empty);
    }

    private static bool? ReadFastStartupEnabled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(PowerSessionPath);
            if (key?.GetValue("HiberbootEnabled") is int val)
                return val != 0;
        }
        catch { }

        return null;
    }
}
