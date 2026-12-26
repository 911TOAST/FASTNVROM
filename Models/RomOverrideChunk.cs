namespace FASTNVROM.Models;

/// <summary>
/// Represents one NVIDIA driver romOverrideXX registry patch chunk.
/// Binary format: [5-byte VBIOS version] + [3-byte LE offset] + [2-byte BE length] + [payload bytes]
/// </summary>
public sealed class RomOverrideChunk
{
    public int Index { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Offset { get; init; }
    public int Length { get; init; }
    public byte[] StockBytes { get; init; } = [];
    public byte[] Payload { get; init; } = [];
    public string HexEntry { get; init; } = string.Empty;

    public string OffsetHex => $"0x{Offset:X6}";
    public string LengthDisplay => $"{Length} B";
    public string PreviewBytes
    {
        get
        {
            string mod = string.Join(" ", Payload.Skip(10).Take(8).Select(b => $"{b:X2}")) + (Length > 8 ? " …" : "");
            if (StockBytes.Length == 0) return mod;
            string stk = string.Join(" ", StockBytes.Take(8).Select(b => $"{b:X2}")) + (Length > 8 ? " …" : "");
            return $"{stk}  →  {mod}";
        }
    }
}

public sealed record RomPatchBuildResult(
    bool Success,
    string Message,
    int TotalDiffBytes,
    List<RomOverrideChunk> Chunks,
    string ApplyRegContent,
    string RemoveRegContent,
    string FullRegistryKey);
