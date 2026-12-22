using System.IO.Compression;
using GW2EIEvtcParser.Exceptions;

namespace GW2EIEvtcParser.ParserHelpers;

/// <summary>
/// Class containing the supported file formats by Elite Insights.
/// </summary>
public static class FileFormatsUtils
{
    public static Stream SupportedEvtcFileToStream(string filePath)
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

    public static (byte[],string) SupportedEvtcFileToZipBytes(FileInfo file)
    {
        if (SupportedFileFormats.IsCompressedFormat(file.FullName))
        {
            if (file.FullName.EndsWith(SupportedFileFormats.EvtcBr, StringComparison.OrdinalIgnoreCase))
            {
                return BrotliFileToZipBytes(file);
            }
            return (File.ReadAllBytes(file.FullName), file.Name);
        }
        return UncompressedFileToZipBytes(file);
    }

    private static (byte[], string) BrotliFileToZipBytes( FileInfo brotliFile, CompressionLevel zipCompressionLevel = CompressionLevel.Optimal)
    {
        string entryName = brotliFile.Name.Replace(SupportedFileFormats.EvtcBr, SupportedFileFormats.Evtc);
        using var zipMemoryStream = new MemoryStream();
        using (var archive = new ZipArchive(zipMemoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName, zipCompressionLevel);

            using FileStream fileStream = brotliFile.OpenRead();
            using var brotliStream = new BrotliStream(fileStream, CompressionMode.Decompress);
            using Stream entryStream = entry.Open();

            brotliStream.CopyTo(entryStream);
        }

        return (zipMemoryStream.ToArray(), entryName.Replace(SupportedFileFormats.Evtc, SupportedFileFormats.EvtcZip));
    }
    private static (byte[],string) UncompressedFileToZipBytes( FileInfo file,CompressionLevel zipCompressionLevel = CompressionLevel.Optimal)
    {
        string entryName = file.Name;
        using var zipMemoryStream = new MemoryStream();
        using (var archive = new ZipArchive(zipMemoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName, zipCompressionLevel);

            using FileStream fileStream = file.OpenRead();
            using Stream entryStream = entry.Open();

            fileStream.CopyTo(entryStream);
        }

        return (zipMemoryStream.ToArray(), entryName.Replace(SupportedFileFormats.Evtc, SupportedFileFormats.EvtcZip));
    }
}
