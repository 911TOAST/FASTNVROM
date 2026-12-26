using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using FASTNVROM.Models;

namespace FASTNVROM.Services;

/// <summary>
/// Implements the exact NVIDIA driver romOverrideXX registry patch builder from apply_romoverride_bat (2).bat:
/// - Diffs stock vs modded ROM byte-for-byte
/// - Merges diff indices into chunks where (gap <= 6) and (chunkLen <= 75)
/// - Encodes payload as [5B VBIOS version] + [3B LE offset] + [2B BE length] + [mod bytes]
/// - Writes UTF-16 LE .reg files and imports/removes them via reg.exe with UAC elevation
/// </summary>
public sealed class RomPatchService
{
    public static byte[] ParseVbiosVersionBytes(string? vbiosVersion)
    {
        if (string.IsNullOrWhiteSpace(vbiosVersion))
            return [0x82, 0x07, 0xA9, 0x00, 0x01];

        string[] parts = vbiosVersion.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 5)
        {
            byte[] parsed = new byte[5];
            bool allOk = true;
            for (int i = 0; i < 5; i++)
            {
                if (!byte.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, null, out parsed[i]))
                {
                    allOk = false;
                    break;
                }
            }
            if (allOk) return parsed;
        }

        return [0x82, 0x07, 0xA9, 0x00, 0x01];
    }

    public RomPatchBuildResult BuildPatch(
        RomFileInfo stock,
        RomFileInfo modded,
        string fullRegistryKey,
        string vbiosVersion)
    {
        if (stock.RawBytes.Length == 0 || modded.RawBytes.Length == 0)
            return new RomPatchBuildResult(false, "Load both a stock ROM and a modded ROM first.", 0, [], "", "", fullRegistryKey);

        if (stock.RawBytes.Length != modded.RawBytes.Length)
            return new RomPatchBuildResult(
                false,
                $"ROM size mismatch: stock is {stock.SizeBytes:N0} B, modded is {modded.SizeBytes:N0} B.",
                0, [], "", "", fullRegistryKey);

        byte[] sb = stock.RawBytes;
        byte[] mb = modded.RawBytes;

        var diffs = new List<int>();
        for (int i = 0; i < sb.Length; i++)
        {
            if (sb[i] != mb[i]) diffs.Add(i);
        }

        if (diffs.Count == 0)
            return new RomPatchBuildResult(false, "No byte differences found between stock and modded ROM.", 0, [], "", "", fullRegistryKey);

        // Exact chunking algorithm from apply_romoverride_bat (2).bat
        var ranges = new List<(int Start, int Length)>();
        int st = diffs[0];
        int en = diffs[0];
        for (int k = 1; k < diffs.Count; k++)
        {
            if ((diffs[k] - en) <= 6 && (diffs[k] - st + 1) <= 75)
            {
                en = diffs[k];
            }
            else
            {
                ranges.Add((st, en - st + 1));
                st = diffs[k];
                en = diffs[k];
            }
        }
        ranges.Add((st, en - st + 1));

        byte[] ver = ParseVbiosVersionBytes(vbiosVersion);
        var chunks = new List<RomOverrideChunk>(ranges.Count);
        var apply = new StringBuilder();
        var remove = new StringBuilder();

        apply.AppendLine("Windows Registry Editor Version 5.00");
        apply.AppendLine();
        apply.AppendLine($"[{fullRegistryKey}]");

        remove.AppendLine("Windows Registry Editor Version 5.00");
        remove.AppendLine();
        remove.AppendLine($"[{fullRegistryKey}]");

        for (int c = 0; c < ranges.Count; c++)
        {
            var (start, len) = ranges[c];
            string name = $"romOverride{c:X2}";

            byte[] header =
            [
                (byte)(start & 0xFF),
                (byte)((start >> 8) & 0xFF),
                (byte)((start >> 16) & 0xFF),
                (byte)((len >> 8) & 0xFF),
                (byte)(len & 0xFF)
            ];

            byte[] payload = new byte[ver.Length + header.Length + len];
            Buffer.BlockCopy(ver, 0, payload, 0, ver.Length);
            Buffer.BlockCopy(header, 0, payload, ver.Length, header.Length);
            Buffer.BlockCopy(mb, start, payload, ver.Length + header.Length, len);

            string hexCsv = string.Join(",", payload.Select(b => $"{b:x2}"));
            string line = $"\"{name}\"=hex:{hexCsv}";

            apply.AppendLine(line);
            remove.AppendLine($"\"{name}\"=-");

            chunks.Add(new RomOverrideChunk
            {
                Index = c,
                Name = name,
                Offset = start,
                Length = len,
                Payload = payload,
                HexEntry = line
            });
        }

        string verLabel = string.Join(".", ver.Select(b => $"{b:x2}"));
        string checksumNote = modded.IsChecksumValid
            ? "modded checksum 0x00 OK"
            : $"warning: modded checksum is 0x{modded.ChecksumMod256:X2}";

        return new RomPatchBuildResult(
            true,
            $"Built {chunks.Count} romOverride entries ({diffs.Count} diff bytes, version {verLabel}, {checksumNote}).",
            diffs.Count,
            chunks,
            apply.ToString(),
            remove.ToString(),
            fullRegistryKey);
    }

    public async Task<(string ApplyPath, string RemovePath)> SaveRegFilesAsync(
        string outputDir,
        RomPatchBuildResult patch,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(outputDir);
        string applyPath = Path.Combine(outputDir, "apply_romOverride.reg");
        string removePath = Path.Combine(outputDir, "remove_romOverride.reg");

        await File.WriteAllTextAsync(applyPath, patch.ApplyRegContent, Encoding.Unicode, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(removePath, patch.RemoveRegContent, Encoding.Unicode, ct).ConfigureAwait(false);

        return (applyPath, removePath);
    }

    public async Task<(bool Success, string Message)> ImportRegElevatedAsync(string regFilePath, CancellationToken ct = default)
    {
        if (!File.Exists(regFilePath))
            return (false, $"Registry file not found: {regFilePath}");

        var psi = new ProcessStartInfo
        {
            FileName = "reg.exe",
            Arguments = $"import \"{regFilePath}\"",
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
                return (false, "Could not start reg.exe.");

            await proc.WaitForExitAsync(ct).ConfigureAwait(false);
            return proc.ExitCode == 0
                ? (true, $"Imported {Path.GetFileName(regFilePath)}. Restart Windows for the driver to load the override.")
                : (false, $"reg.exe exited with code {proc.ExitCode}.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "Administrator permission was cancelled.");
        }
        catch (Exception ex)
        {
            return (false, $"Failed to import registry patch: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> ClearAllRomOverridesElevatedAsync(
        string fullRegistryKey,
        IEnumerable<string> valueNames,
        CancellationToken ct = default)
    {
        var names = valueNames.ToList();
        if (names.Count == 0)
            return (true, "No active romOverride* values to remove.");

        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();
        sb.AppendLine($"[{fullRegistryKey}]");
        foreach (string name in names)
            sb.AppendLine($"\"{name}\"=-");

        string tempReg = Path.Combine(Path.GetTempPath(), $"fastnvrom_clear_{Guid.NewGuid():N}.reg");
        try
        {
            await File.WriteAllTextAsync(tempReg, sb.ToString(), Encoding.Unicode, ct).ConfigureAwait(false);
            return await ImportRegElevatedAsync(tempReg, ct).ConfigureAwait(false);
        }
        finally
        {
            try { if (File.Exists(tempReg)) File.Delete(tempReg); } catch { }
        }
    }
}
