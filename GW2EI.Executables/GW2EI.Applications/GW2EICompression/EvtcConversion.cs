using System.IO.Compression;
using static GW2EIEvtcParser.ParserHelpers.SupportedFileFormats;

namespace GW2EIEvtcConversion;

public sealed class EvtcConversion
{
    public readonly record struct EvtcConversionResult(
        string InputPath,
        string OutputPath,
        long InputSizeBytes,
        long OutputSizeBytes);

    private const int BufferSize = 64 * 1024;
    private const FileOptions Options = FileOptions.Asynchronous | FileOptions.SequentialScan;

    public static async Task<EvtcConversionResult> ConvertAsync(InputFile inputFile, string targetExtension, EvtcConversionOptions options, CancellationToken cancellationToken = default)
    {
        string outputPath = Path.Combine(Path.GetDirectoryName(inputFile.Path)!, inputFile.BaseName + targetExtension);
        string temporaryPath = outputPath + TmpBr;
        long inputSize = new FileInfo(inputFile.Path).Length;
        bool temporaryFileCreated = false;

        try
        {
            await using (FileStream output = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, Options))
            {
                temporaryFileCreated = true;
                await WriteOutputAsync(inputFile, targetExtension, output, options, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();

            File.Move(temporaryPath, outputPath, options.OverwriteExisting);

            return new EvtcConversionResult(inputFile.Path, outputPath, inputSize, new FileInfo(outputPath).Length);
        }
        finally
        {
            if (temporaryFileCreated)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (IOException ex)
                {
                    Console.Error.WriteLine($"Failed to delete temporary file: {temporaryPath}. Exception: {ex.Message}");
                }
            }
        }
    }

    private static async Task WriteOutputAsync(InputFile inputFile, string targetFormat, Stream output, EvtcConversionOptions options, CancellationToken cancellationToken)
    {
        switch (targetFormat)
        {
            case Evtc:
                await CopyEvtcToAsync(inputFile, output, cancellationToken).ConfigureAwait(false);
                break;
            case ZEvtc:
            case EvtcZip:
                using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
                {
                    ZipArchiveEntry entry = archive.CreateEntry(inputFile.BaseName + Evtc, options.CompressionLevel);
                    await using Stream entryStream = entry.Open();
                    await CopyEvtcToAsync(inputFile, entryStream, cancellationToken).ConfigureAwait(false);
                }
                break;
            case EvtcBr:
                await using (var brotliStream = new BrotliStream(output, options.CompressionLevel, leaveOpen: true))
                {
                    await CopyEvtcToAsync(inputFile, brotliStream, cancellationToken).ConfigureAwait(false);
                }
                break;
            default:
                throw new NotSupportedException($"Unsupported output format: {targetFormat}");
        }
    }

    private static async Task CopyEvtcToAsync(InputFile inputFile, Stream destination, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(inputFile.Path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, Options);

        switch (inputFile.Format)
        {
            case Evtc:
                await input.CopyToAsync(destination, BufferSize, cancellationToken).ConfigureAwait(false);
                break;
            case ZEvtc:
            case EvtcZip:
                using (var archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true))
                {
                    ZipArchiveEntry[] entries =
                    [
                        .. archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name))
                    ];

                    if (entries.Length != 1)
                    {
                        throw new InvalidDataException($"Expected exactly one file inside the ZIP archive, but found {entries.Length}.");
                    }

                    await using Stream entryStream = entries[0].Open();

                    await entryStream.CopyToAsync(destination, BufferSize, cancellationToken).ConfigureAwait(false);
                }
                break;
            case EvtcBr:
                await using (var brotliStream = new BrotliStream(input, CompressionMode.Decompress, leaveOpen: true))
                {
                    await brotliStream.CopyToAsync(destination, BufferSize, cancellationToken).ConfigureAwait(false);
                }
                break;
            default:
                throw new NotSupportedException($"Unsupported input format: {inputFile.Format}");
        }
    }
}
