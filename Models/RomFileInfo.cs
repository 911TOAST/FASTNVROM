namespace FASTNVROM.Models;

/// <summary>
/// Parsed & validated NVIDIA VBIOS (.rom / .bin) image.
/// </summary>
public sealed class RomFileInfo
{
    public bool IsValid { get; init; }
    public string FilePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public bool HasRomSignature { get; init; }
    public string SignatureHex { get; init; } = "N/A";
    public bool Is512ByteAligned { get; init; }
    public byte ChecksumMod256 { get; init; }
    public bool IsChecksumValid => ChecksumMod256 == 0;
    public int? PcirOffset { get; init; }
    public string? VendorId { get; init; }
    public string? DeviceId { get; init; }
    public bool IsNvidiaVendor { get; init; }
    public string Sha256 { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
    public byte[] RawBytes { get; init; } = [];

    public string FormattedSize => $"{SizeBytes / 1024.0:F1} KB ({SizeBytes:N0} bytes)";
    public string PciDisplay => VendorId is not null ? $"{VendorId}:{DeviceId}" : "N/A";
    public string ChecksumDisplay => $"0x{ChecksumMod256:X2} ({(IsChecksumValid ? "OK" : "Mismatch")})";
    public string DiagnosticsSummary => IsValid
        ? $"{SizeBytes / 1024.0:F0} KB · PCI {PciDisplay} · Sum 0x{ChecksumMod256:X2}{(IsChecksumValid ? " OK" : "!")} · {(Is512ByteAligned ? "512B" : "Unaligned")}"
        : (ErrorMessage ?? "Invalid ROM");
}
