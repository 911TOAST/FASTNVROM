using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using FASTNVROM.Models;

namespace FASTNVROM.Services;

public sealed record DumpOutcome(bool Success, string? FilePath, string Message);

/// <summary>
/// Handles reading/validating .rom/.bin VBIOS images and optional automatic dumping via nvflash64.exe.
/// </summary>
public sealed class RomDumpService
{
    private const long MinBytes = 16 * 1024;
    private const long MaxBytes = 8 * 1024 * 1024;

    public string? FindNvflash()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Assets", "Tools", "nvflash64.exe"),
            Path.Combine(baseDir, "Assets", "Tools", "nvflash.exe"),
            Path.Combine(baseDir, "tools", "nvflash64.exe"),
            Path.Combine(baseDir, "nvflash64.exe")
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    public async Task<DumpOutcome> DumpWithNvflashAsync(string outputDir, string gpuName, CancellationToken ct = default)
    {
        string? nvflash = FindNvflash();
        if (nvflash is null)
        {
            return new DumpOutcome(
                false,
                null,
                "nvflash64.exe was not found in Assets\\Tools\\. Pick or drop an existing stock .rom / .bin file instead.");
        }

        Directory.CreateDirectory(outputDir);
        string safeName = string.Concat(gpuName.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == ' ' ? '_' : c));
        string outPath = Path.Combine(outputDir, $"stock_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.bin");

        bool elevated = IsAdmin();
        var psi = new ProcessStartInfo
        {
            FileName = nvflash,
            Arguments = $"--save \"{outPath}\"",
            WorkingDirectory = Path.GetDirectoryName(nvflash) ?? AppContext.BaseDirectory,
            UseShellExecute = !elevated,
            Verb = elevated ? string.Empty : "runas",
            CreateNoWindow = elevated
        };

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
                return new DumpOutcome(false, null, "Failed to start nvflash process.");

            await proc.WaitForExitAsync(ct).ConfigureAwait(false);
            if (File.Exists(outPath) && new FileInfo(outPath).Length >= MinBytes)
                return new DumpOutcome(true, outPath, $"Dumped stock VBIOS to {Path.GetFileName(outPath)}.");

            return new DumpOutcome(false, null, $"nvflash exited with code {proc.ExitCode} without creating a ROM file.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new DumpOutcome(false, null, "UAC elevation was cancelled.");
        }
        catch (Exception ex)
        {
            return new DumpOutcome(false, null, $"Dump failed: {ex.Message}");
        }
    }

    public async Task<RomFileInfo> LoadAndValidateAsync(string filePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new RomFileInfo
            {
                IsValid = false,
                FilePath = filePath,
                FileName = Path.GetFileName(filePath),
                ErrorMessage = "File not found."
            };
        }

        var fi = new FileInfo(filePath);
        if (fi.Length < MinBytes || fi.Length > MaxBytes)
        {
            return new RomFileInfo
            {
                IsValid = false,
                FilePath = filePath,
                FileName = fi.Name,
                SizeBytes = fi.Length,
                ErrorMessage = $"Unexpected ROM size ({fi.Length:N0} bytes). Expected 16 KB – 8 MB."
            };
        }

        byte[] bytes = await File.ReadAllBytesAsync(filePath, ct).ConfigureAwait(false);
        bool hasMagic = bytes.Length >= 2 && bytes[0] == 0x55 && bytes[1] == 0xAA;
        string magicHex = bytes.Length >= 2 ? $"0x{bytes[0]:X2} 0x{bytes[1]:X2}" : "N/A";
        bool aligned = bytes.Length % 512 == 0;

        long sum = 0;
        foreach (byte b in bytes) sum += b;
        byte checksumMod256 = (byte)(sum % 256);

        int? pcir = FindPcir(bytes);
        string? vid = null;
        string? did = null;
        bool isNvidia = false;
        if (pcir is int off && off + 8 <= bytes.Length)
        {
            ushort v = BitConverter.ToUInt16(bytes, off + 4);
            ushort d = BitConverter.ToUInt16(bytes, off + 6);
            vid = $"{v:X4}";
            did = $"{d:X4}";
            isNvidia = v == 0x10DE;
        }

        string sha256 = Convert.ToHexString(SHA256.HashData(bytes));
        return new RomFileInfo
        {
            IsValid = hasMagic,
            FilePath = filePath,
            FileName = fi.Name,
            SizeBytes = fi.Length,
            HasRomSignature = hasMagic,
            SignatureHex = magicHex,
            Is512ByteAligned = aligned,
            ChecksumMod256 = checksumMod256,
            PcirOffset = pcir,
            VendorId = vid,
            DeviceId = did,
            IsNvidiaVendor = isNvidia,
            Sha256 = sha256,
            RawBytes = bytes,
            ErrorMessage = hasMagic ? null : $"Missing 0x55 0xAA ROM signature (found {magicHex})."
        };
    }

    private static int? FindPcir(byte[] data)
    {
        int limit = Math.Min(data.Length - 8, 64 * 1024);
        for (int i = 0; i < limit; i++)
        {
            if (data[i] == (byte)'P' && data[i + 1] == (byte)'C' && data[i + 2] == (byte)'I' && data[i + 3] == (byte)'R')
                return i;
        }
        return null;
    }

    private static bool IsAdmin()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
