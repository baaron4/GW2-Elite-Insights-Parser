using System.IO.Compression;
using System.Reflection;
using static GW2EIEvtcParser.ParserHelpers.SupportedFileFormats;

namespace GW2EIEvtcConversion;

internal static class Program
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static char ArgStart = '-';
    private static async Task<int> Main(string[] args)
    {
        List<string> directoriesToCleanUp = [];
        try
        {
            // Arg processing
            if (args.Length == 0 || args.Contains("-h"))
            {
                PrintHelp();
                return 0;
            }
            if (args.Contains("-v"))
            {
                Console.WriteLine($"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty}");
                return 0;
            }
            if (!args.Contains("-input_formats"))
            {
                Console.WriteLine("Missing mandatory argument -input_formats.");
                PrintHelp();
                return 1;
            }
            if (!args.Contains("-output_format"))
            {
                Console.WriteLine("Missing mandatory argument -output_format.");
                PrintHelp();
                return 1;
            }
            // Compression level
            var compressionLevel = CompressionLevel.SmallestSize;
            if (args.Contains("-compression_level"))
            {
                var compressionLevelArgs = args[args.IndexOf("-compression_level") + 1];
                switch (compressionLevelArgs)
                {
                    case "1":
                        compressionLevel = CompressionLevel.Fastest;
                        Console.WriteLine("Selected fastest compression.");
                        break;
                    case "2":
                        compressionLevel = CompressionLevel.Optimal;
                        Console.WriteLine("Selected optimal compression.");
                        break;
                    case "3":
                        compressionLevel = CompressionLevel.SmallestSize;
                        Console.WriteLine("Selected smallest size compression.");
                        break;
                    default:
                        Console.WriteLine("Invalid argument, defaulting to smallest size compression.");
                        break;
                }
            }
            var overwrite = !args.Contains("-keep_existing");
            // Input formats
            var inputFormats = new HashSet<string>();
            {
                var indexOfInputFormats = args.IndexOf("-input_formats");
                for (var i = indexOfInputFormats + 1; i < args.Length; i++)
                {
                    var inputFormat = args[i];
                    if (inputFormat.StartsWith(ArgStart))
                    {
                        break;
                    }
                    switch (inputFormat)
                    {
                        case "1":
                            inputFormats.Add(Evtc);
                            Console.WriteLine("Selected evtc as input.");
                            break;
                        case "2":
                            inputFormats.Add(EvtcZip);
                            Console.WriteLine("Selected evtc.zip as input.");
                            break;
                        case "3":
                            inputFormats.Add(ZEvtc);
                            Console.WriteLine("Selected zevtc as input.");
                            break;
                        case "4":
                            inputFormats.Add(EvtcBr);
                            Console.WriteLine("Selected evtc.br as input.");
                            break;
                        case "all":
                            inputFormats.Add(Evtc);
                            inputFormats.Add(EvtcZip);
                            inputFormats.Add(ZEvtc);
                            inputFormats.Add(EvtcBr);
                            Console.WriteLine("Selected all supported formats as input.");
                            break;
                        default:
                            Console.WriteLine($"Invalid input format argument {inputFormat}");
                            break;
                    }
                }
                if (inputFormats.Count == 0)
                {
                    Console.WriteLine("No valid -input_formats provided");
                    PrintHelp();
                    return 1;
                }
            }
            // Target format
            string targetFormat;
            {
                string targetFormatArg = args[args.IndexOf("-output_format") + 1];
                switch (targetFormatArg)
                {
                    case "1":
                        targetFormat = Evtc;
                        Console.WriteLine("Selected evtc as output.");
                        break;
                    case "2":
                        targetFormat = EvtcZip;
                        Console.WriteLine("Selected evtc.zip as output.");
                        break;
                    case "3":
                        targetFormat = ZEvtc;
                        Console.WriteLine("Selected zevtc as output.");
                        break;
                    case "4":
                        targetFormat = EvtcBr;
                        Console.WriteLine("Selected evtc.br as output.");
                        break;
                    default:
                        Console.WriteLine($"Invalid output format argument {targetFormatArg}");
                        PrintHelp();
                        return 1;
                }
            }
            inputFormats.Remove(targetFormat);
            // Files
            List<InputFile> files = [];
            {
                if (args.Contains("-path"))
                {
                    var pathIndex = args.IndexOf("-path");
                    string inputPath = args[pathIndex + 1];
                    Console.WriteLine($"Adding files from {inputPath}");
                    files.AddRange(CollectFiles(inputPath));
                    directoriesToCleanUp.Add(inputPath);
                }
                if (args.Contains("-files"))
                {
                    var filesIndex = args.IndexOf("-files");
                    for (var i = filesIndex + 1; i < args.Length; i++)
                    {
                        var file = args[i];
                        if (file.StartsWith(ArgStart))
                        {
                            break;
                        }
                        if (Path.Exists(file))
                        {
                            var inputFile = InputFile.FromPath(file);
                            if (inputFile != null)
                            {
                                Console.WriteLine($"Adding {file}");
                                directoriesToCleanUp.Add(Path.GetDirectoryName(file)!);
                                files.Add(inputFile);
                            }
                        }
                    }
                }
            }
            bool deleteOriginals = args.Contains("-delete_originals");
            // Processing
            var options = new EvtcConversionOptions()
            {
                CompressionLevel = compressionLevel,
                OverwriteExisting = overwrite
            };
            foreach (var directoryToCleanUp in directoriesToCleanUp)
            {
                CleanupTemporaryFiles(directoryToCleanUp);
            }
            var selectedFiles = files.Where(file => inputFormats.Contains(file.Format)).ToList();

            Console.WriteLine();
            Console.WriteLine($"Supported files found: {selectedFiles.Count:N0}");

            if (selectedFiles.Count == 0)
            {
                Console.WriteLine("No supported files found.");
                PrintHelp();
                return 1;
            }

            int skipped = files.Count - selectedFiles.Count;
            int converted = 0;
            int failed = 0;
            var successfullyConverted = new List<InputFile>();
            {
                Console.WriteLine();
                Console.WriteLine($"Starting conversion {string.Join(',', inputFormats)} -> {targetFormat}");
                for (int i = 0; i < selectedFiles.Count; i++)
                {
                    InputFile inputFile = selectedFiles[i];

                    Console.WriteLine();
                    Console.WriteLine($"[{i + 1:N0}/{selectedFiles.Count:N0}] {Path.GetFileName(inputFile.Path)}");

                    try
                    {
                        var result = await EvtcConversion.ConvertAsync(inputFile, targetFormat, options);

                        Console.WriteLine("  SUCCESS");
                        Console.WriteLine($"  Output: {result.OutputPath}");
                        Console.WriteLine($"  Input size:  {result.InputSizeBytes:N0} bytes");
                        Console.WriteLine($"  Output size: {result.OutputSizeBytes:N0} bytes");

                        converted++;
                        successfullyConverted.Add(inputFile);
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Console.WriteLine("  FAILED");
                        Console.WriteLine($"  Reason: {ex.Message}");
                    }
                }

            }
            int deleted = 0;
            if (deleteOriginals)
            {
                Console.WriteLine("Deleting converted files.");
                deleted = DeleteOriginals(successfullyConverted);
            }

            Console.WriteLine();
            Console.WriteLine("Conversion summary");
            Console.WriteLine();
            Console.WriteLine($"Files found:     {files.Count:N0}");
            Console.WriteLine($"Files selected:  {selectedFiles.Count:N0}");
            Console.WriteLine($"Files converted: {converted:N0}");
            Console.WriteLine($"Files failed:    {failed:N0}");
            Console.WriteLine($"Files skipped:   {skipped:N0}");
            Console.WriteLine($"Files deleted:   {deleted:N0}");
            Console.WriteLine();

            return 0;
        }
        catch (IndexOutOfRangeException indexEx)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine($"Fatal error, missing arguments: {indexEx.Message}");
            PrintHelp();
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine($"Fatal error: {ex.Message}");
            return 1;
        }
        finally
        {
            foreach (var directoryToCleanUp in directoriesToCleanUp)
            {
                CleanupTemporaryFiles(directoryToCleanUp);
            }
        }
    }

    private static List<InputFile> CollectFiles(string inputPath)
    {
        string fullPath = Path.GetFullPath(inputPath);
        var files = new List<InputFile>();

        if (Directory.Exists(fullPath))
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                ReturnSpecialDirectories = false,
                AttributesToSkip = 0
            };

            try
            {
                foreach (string file in Directory.EnumerateFiles(fullPath, "*", options))
                {
                    var inputFile = InputFile.FromPath(file);
                    bool supported = inputFile is not null;

                    if (inputFile is not null)
                    {
                        files.Add(inputFile);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not completely scan folder: {ex.Message}");
            }
        }
        else if (File.Exists(fullPath))
        {
            var inputFile = InputFile.FromPath(fullPath);

            if (inputFile is not null)
            {
                files.Add(inputFile);
            }
            else
            {
                Console.WriteLine($"Unsupported file ignored: {Path.GetFileName(fullPath)}");
            }
        }
        else
        {
            Console.WriteLine($"Path does not exist: {fullPath}");
        }

        return [.. files.OrderBy(file => file.Path, PathComparer)];
    }

    private static int DeleteOriginals(List<InputFile> successfullyConverted)
    {
        if (successfullyConverted.Count == 0)
        {
            Console.WriteLine();
            Console.WriteLine("No original files to delete.");
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine("Original files");
        Console.WriteLine();
        Console.WriteLine($"Successfully converted: {successfullyConverted.Count:N0}");
        Console.WriteLine();

        int deleted = 0;

        foreach (InputFile inputFile in successfullyConverted)
        {
            try
            {
                File.Delete(inputFile.Path);
                deleted++;
                Console.WriteLine($"Deleted: {Path.GetFileName(inputFile.Path)}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not delete {inputFile.Path}: {ex.Message}");
            }
        }

        return deleted;
    }

    private static void CleanupTemporaryFiles(string inputPath)
    {
        bool dirExists = Directory.Exists(inputPath);
        bool fileExists = !dirExists && File.Exists(inputPath);

        string? root = dirExists ? Path.GetFullPath(inputPath) : fileExists ? Path.GetDirectoryName(Path.GetFullPath(inputPath)) : null;

        if (root is null)
        {
            return;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            ReturnSpecialDirectories = false,
            AttributesToSkip = 0
        };

        try
        {
            foreach (string file in Directory.EnumerateFiles(root, "*", options))
            {
                if (!IsTemporaryCompressedFormat(file))
                {
                    continue;
                }

                try
                {
                    File.Delete(file);
                    Console.WriteLine($"Temporary file deleted: {file}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Could not delete temporary file {file}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not completely clean temporary files: {ex.Message}");
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"{Path.GetFileName(Environment.ProcessPath)} [arguments]");
        Console.WriteLine("");
        Console.WriteLine("-h : shows help and then exists");
        Console.WriteLine("-v : shows current version and then exits");
        Console.WriteLine("-input_formats [formats] : mandatory argument, indicates which formats to convert, multiple inputs accepted. In:");
        Console.WriteLine("     1: for evtc.");
        Console.WriteLine("     2: for evtc.zip.");
        Console.WriteLine("     3: for zevtc.");
        Console.WriteLine("     4: for evtc.br.");
        Console.WriteLine("all: for all supported formats.");
        Console.WriteLine("-output_format [format] : mandatory argument, indicates which format to convert to. In:");
        Console.WriteLine("     1: for evtc.");
        Console.WriteLine("     2: for evtc.zip.");
        Console.WriteLine("     3: for zevtc.");
        Console.WriteLine("     4: for evtc.br.");
        Console.WriteLine("-compression_level [level] : optional argument, indicates how aggresive the compression will be. In:");
        Console.WriteLine("     1: for fastest.");
        Console.WriteLine("     2: for optimal.");
        Console.WriteLine("     3: for smallest size.");
        Console.WriteLine(" Will default to smallest size");
        Console.WriteLine("-path [path] : optional argument, indicates from where files will be fetched.");
        Console.WriteLine("-files [list of files] : optional argument, list of files to process.");
        Console.WriteLine("-keep_existing : if provided, the process will not overwrite existing files, false by default.");
        Console.WriteLine("-delete_originals : if provided, the process will delete files that it has converted, false by default.");
    }
}
