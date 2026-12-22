using System.IO.Compression;
using GW2EIEvtcParser.Exceptions;

namespace GW2EIEvtcParser.ParserHelpers;

/// <summary>
/// Class containing the supported file formats by Elite Insights.
/// </summary>
public static class FileFormatsUtils
{
    public static Stream FileToStream(string filePath)
    {
        if (filePath.EndsWith(SupportedFileFormats.EvtcBr, StringComparison.OrdinalIgnoreCase))
        {
            return ReadBrotliToMemoryStream(filePath);
        } 
        else if (filePath.EndsWith(SupportedFileFormats.EvtcZip, StringComparison.OrdinalIgnoreCase) || filePath.EndsWith(SupportedFileFormats.ZEvtc, StringComparison.OrdinalIgnoreCase))
        {
            return ReadZipToMemoryStream(filePath);
        }
        var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read)
        {
            Position = 0
        };
        return fs;
    }
    private static MemoryStream ReadBrotliToMemoryStream(string filePath)
    {
        using var fileStream = File.OpenRead(filePath);
        using var brotliStream = new BrotliStream(fileStream, CompressionMode.Decompress);

        var memoryStream = new MemoryStream();
        brotliStream.CopyTo(memoryStream);
        // Reset position so callers can read from the start immediately
        memoryStream.Position = 0;
        return memoryStream;
    }
    private static MemoryStream ReadZipToMemoryStream(string filePath)
    {
        using var fileStream = File.OpenRead(filePath);
        using var arch = new ZipArchive(fileStream, ZipArchiveMode.Read);
        if (arch.Entries.Count != 1)
        {
            throw new EvtcFileException("Invalid Archive");
        }
        using Stream data = arch.Entries[0].Open();

        var memoryStream = new MemoryStream();
        data.CopyTo(memoryStream);
        // Reset position so callers can read from the start immediately
        memoryStream.Position = 0;
        return memoryStream;
    }
}
