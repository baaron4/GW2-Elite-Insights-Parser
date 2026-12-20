using System.IO.Compression;

namespace GW2EIEvtcConversion;

public sealed class EvtcConversionOptions
{
    public CompressionLevel CompressionLevel { get; init; } = CompressionLevel.SmallestSize;
    public bool OverwriteExisting { get; init; }
}
