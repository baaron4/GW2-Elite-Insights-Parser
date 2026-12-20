using static GW2EIEvtcParser.ParserHelpers.SupportedFileFormats;

namespace GW2EIEvtcConversion;

internal static class Program
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static async Task<int> Main(string[] args)
    {
        string inputPath = "";

        try
        {
            inputPath = args.Length > 0 ? args[0] : ReadInputPath();

            CleanupTemporaryFiles(inputPath);

            List<InputFile> files = CollectFiles(inputPath);

            Console.WriteLine();
            Console.WriteLine($"Supported files found: {files.Count:N0}");

            if (files.Count == 0)
            {
                Console.WriteLine("No supported files found.");
                return 0;
            }

            string? selectedInputFormat = ChooseInputFormat(files);

            List<InputFile> selectedFiles = selectedInputFormat is null ? [] : files.Where(file => file.Format == selectedInputFormat).ToList();

            string? targetFormat = null;

            if (selectedInputFormat is not null)
            {
                Console.WriteLine();
                Console.WriteLine($"Selected input format: {selectedInputFormat}");
                Console.WriteLine($"Files: {selectedFiles.Count:N0}");

                targetFormat = ChooseConversion(selectedInputFormat);
            }
            else
            {
                Console.WriteLine("No input format selected.");
            }

            int skipped = files.Count - selectedFiles.Count;

            if (targetFormat is null)
            {
                skipped += selectedFiles.Count;
            }

            Console.WriteLine();
            Console.WriteLine($"Starting conversion {selectedInputFormat} -> {targetFormat}");

            var options = new EvtcConversionOptions();
            int converted = 0;
            int failed = 0;
            var successfullyConverted = new List<InputFile>();

            if (targetFormat is not null)
            {
                for (int i = 0; i < selectedFiles.Count; i++)
                {
                    InputFile inputFile = selectedFiles[i];

                    Console.WriteLine();
                    Console.WriteLine($"[{i + 1:N0}/{selectedFiles.Count:N0}] {Path.GetFileName(inputFile.Path)}");

                    try
                    {
                        EvtcConversionResult result = await EvtcConversion.ConvertAsync(inputFile, targetFormat, options);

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

            int deleted = DeleteOriginals(successfullyConverted);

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
            CleanupTemporaryFiles(inputPath);
            Console.WriteLine();
            Console.Write("Press Enter to close...");
            Console.ReadLine();
        }
    }

    private static string ReadInputPath()
    {
        while (true)
        {
            Console.Write("Input file or folder path: ");

            string? path = Console.ReadLine()?.Trim().Trim('"');

            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }

            Console.WriteLine("Path cannot be empty.");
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

    private static string? ChooseInputFormat(List<InputFile> files)
    {
        var formats = files.GroupBy(file => file.Format).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase).ToList();

        Console.WriteLine();
        Console.WriteLine("Select input format to convert");

        for (int i = 0; i < formats.Count; i++)
        {
            Console.WriteLine($"{i + 1} - {formats[i].Key} ({formats[i].Count():N0} files)");
        }

        Console.WriteLine("0 - Cancel");
        Console.WriteLine();

        while (true)
        {
            Console.Write("Choose input format: ");

            string? choice = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(choice) || choice == "0")
            {
                return null;
            }

            if (int.TryParse(choice, out int selection) && selection >= 1 && selection <= formats.Count)
            {
                return formats[selection - 1].Key;
            }

            Console.WriteLine("Invalid selection. Try again.");
        }
    }

    private static string? ChooseConversion(string inputFormat)
    {
        Console.WriteLine();
        Console.WriteLine("Available conversions:");

        return inputFormat switch
        {
            Evtc => ReadChoice("Choose conversion: ", ("1", EvtcZip), ("2", EvtcBr)),
            ZEvtc => ReadChoice("Choose conversion: ", ("1", Evtc), ("2", EvtcBr)),
            EvtcZip => ReadChoice("Choose conversion: ", ("1", Evtc), ("2", EvtcBr)),
            EvtcBr => ReadChoice("Choose conversion: ", ("1", Evtc), ("2", EvtcZip)),
            _ => throw new InvalidDataException($"Unsupported format: {inputFormat}")
        };
    }

    private static string? ReadChoice(string prompt, params (string Number, string Extension)[] options)
    {
        foreach (var (Number, Extension) in options)
        {
            Console.WriteLine($"{Number} - {Extension}");
        }

        Console.WriteLine("0 - Skip");
        Console.WriteLine();

        while (true)
        {
            Console.Write(prompt);

            string? choice = Console.ReadLine()?.Trim();

            if (choice is "0" or null)
            {
                return null;
            }

            foreach (var (Number, Extension) in options)
            {
                if (choice == Number)
                {
                    return Extension;
                }
            }

            Console.WriteLine("Invalid selection. Try again.");
        }
    }

    private static int DeleteOriginals(List<InputFile> successfullyConverted)
    {
        Console.WriteLine();
        Console.WriteLine("Original files");
        Console.WriteLine();
        Console.WriteLine($"Successfully converted: {successfullyConverted.Count:N0}");
        Console.WriteLine();
        Console.Write("Delete original files after conversion? If chosing to delete, this action is irreversible. [y/N]: ");

        string? answer = Console.ReadLine()?.Trim();

        if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase) && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine();
            Console.WriteLine("Original files were preserved.");
            return 0;
        }

        if (successfullyConverted.Count == 0)
        {
            Console.WriteLine();
            Console.WriteLine("No original files to delete.");
            return 0;
        }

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
}
