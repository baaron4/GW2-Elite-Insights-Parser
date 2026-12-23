using System.IO.Compression;
using GW2EIEvtcParser.Exceptions;

namespace GW2EIEvtcParser.ParserHelpers;

/// <summary>
/// Class containing the supported file formats by Elite Insights.
/// </summary>
public static class FileFormatsUtils
{
    public static Stream SupportedEvtcFileToStream(EvtcFile inputFile)
    {
        if (inputFile.Format == SupportedFileFormats.EvtcBr)
        {
            return ReadBrotliToMemoryStream(inputFile);
        }
        else if (inputFile.Format == SupportedFileFormats.EvtcZip || inputFile.Format == SupportedFileFormats.ZEvtc)
        {
            return ReadZipToMemoryStream(inputFile);
        }
        var fs = new FileStream(inputFile.Path, FileMode.Open, FileAccess.Read, FileShare.Read)
        {
            Position = 0
        };
        return fs;
    }
    private static MemoryStream ReadBrotliToMemoryStream(EvtcFile inputFile)
    {
        using var fileStream = File.OpenRead(inputFile.Path);
        using var brotliStream = new BrotliStream(fileStream, CompressionMode.Decompress);

        var memoryStream = new MemoryStream();
        brotliStream.CopyTo(memoryStream);
        // Reset position so callers can read from the start immediately
        memoryStream.Position = 0;
        return memoryStream;
    }
    private static MemoryStream ReadZipToMemoryStream(EvtcFile inputFile)
    {
        using var fileStream = File.OpenRead(inputFile.Path);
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

    public static (byte[], string) SupportedEvtcFileToZipBytes(EvtcFile inputFile)
    {
        if (inputFile.IsCompressed)
        {
            if (inputFile.Format == SupportedFileFormats.EvtcBr)
            {
                return BrotliFileToZipBytes(inputFile);
            }
            return (File.ReadAllBytes(inputFile.Path), inputFile.Name);
        }
        return UncompressedFileToZipBytes(inputFile);
    }

    private static (byte[], string) BrotliFileToZipBytes(EvtcFile inputFile, CompressionLevel zipCompressionLevel = CompressionLevel.Optimal)
    {
        string entryName = inputFile.BaseName + SupportedFileFormats.Evtc;
        using var zipMemoryStream = new MemoryStream();
        using (var archive = new ZipArchive(zipMemoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName, zipCompressionLevel);

            using FileStream fileStream = inputFile.FileInfo.OpenRead();
            using var brotliStream = new BrotliStream(fileStream, CompressionMode.Decompress);
            using Stream entryStream = entry.Open();

            brotliStream.CopyTo(entryStream);
        }

        return (zipMemoryStream.ToArray(), inputFile.BaseName + SupportedFileFormats.EvtcZip);
    }
    private static (byte[], string) UncompressedFileToZipBytes(EvtcFile inputFile, CompressionLevel zipCompressionLevel = CompressionLevel.Optimal)
    {
        string entryName = inputFile.Name;
        using var zipMemoryStream = new MemoryStream();
        using (var archive = new ZipArchive(zipMemoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName, zipCompressionLevel);

            using FileStream fileStream = inputFile.FileInfo.OpenRead();
            using Stream entryStream = entry.Open();

            fileStream.CopyTo(entryStream);
        }

        return (zipMemoryStream.ToArray(), inputFile.BaseName + SupportedFileFormats.EvtcZip);
    }
}
