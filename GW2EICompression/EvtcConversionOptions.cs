using System.IO.Compression;

namespace GW2EIEvtcConversion;

public sealed class EvtcConversionOptions
{
    public CompressionLevel BrotliCompressionLevel { get; init; } = CompressionLevel.SmallestSize;
    public CompressionLevel ZipCompressionLevel { get; init; } = CompressionLevel.Optimal;
    public bool OverwriteExisting { get; init; }
}
