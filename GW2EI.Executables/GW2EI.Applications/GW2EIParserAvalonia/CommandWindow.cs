using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using GW2EIParserCommons;

namespace GW2EIParserAvalonia;

internal class CommandWindow
{
    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(StandardHandle nStdHandle);

    [DllImport("kernel32.dll")]
    private static extern FileType GetFileType(IntPtr handle);

    private const int AttachParentProcess = -1;

    private enum StandardHandle
    {
        Input = -10,
        Output = -11,
        Error = -12
    }

    private enum FileType : uint
    {
        Unknown = 0x0000,
        Disk = 0x0001,
        Char = 0x0002,
        Pipe = 0x0003
    }

    private static bool IsRedirected(IntPtr handle)
    {
        FileType fileType = GetFileType(handle);

        return fileType == FileType.Disk || fileType == FileType.Pipe;
    }

    internal static readonly CommandLineOptions TextOutputCommandLineOptions = new();

    internal static readonly CommandLineOptions CompressorCommandLineOptions = new();

    private readonly string[] _args;

    public CommandWindow(string[]? args)
    {
        _args = args ?? [];
    }

    public CommandLineOptions? Initialize()
    {
        var logFiles = new List<string>();
        string configPath = "";

        if (_args.Length == 0)
        {
            return new CommandLineOptions
            {
                LogFiles = logFiles,
                ConfigPath = configPath
            };
        }
        if (_args.Contains("/compressor"))
        {
            return CompressorCommandLineOptions;
        }
        var indicesProcessed = new HashSet<int>(_args.Length);

        if (_args.Contains("-p"))
        {
            indicesProcessed.Add(_args.IndexOf("-p"));
        }
        else if (OperatingSystem.IsWindows())
        {
            /*
             * Magic for windows:
             * - opens a console window if used from a non-console with command line options
             * - fixes output on windows cmd (other consoles tested behaved better)(otherwise no console output or piped file output)
             *
             * We need to do this, because the console output is lazy initialized
             * and if we are redirecting to a file or pipe we want to make sure Console.out points to the correct handle
             * and doesn't init with the console ignoring existing stdout
             */
            if (IsRedirected(GetStdHandle(StandardHandle.Output)))
            {
                _ = Console.Out;
            }

            if (!AttachConsole(AttachParentProcess))
            {
                AllocConsole();
            }

            AttachConsole(AttachParentProcess);
        }

        if (_args.Contains("-h"))
        {
            PrintHelp();
            return TextOutputCommandLineOptions;
        }

        if (_args.Contains("-v"))
        {
            Console.WriteLine($"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty}");
            return TextOutputCommandLineOptions;
        }

        if (_args.Contains("-c"))
        {
            int argPos = Array.IndexOf(_args, "-c");
            try
            {
                CustomSettingsManager.ReadConfig(_args[argPos + 1]);
            }
            catch (Exception)
            {
                Console.WriteLine("Missing arguments for -c");
                PrintHelp();
                return null;
            }
            indicesProcessed.Add(argPos);
            indicesProcessed.Add(argPos + 1);
        }

        var inspectMode = ProgramHelper.InspectionMode.NotApplicable;
        if (_args.Contains("-inspect_ei_full"))
        {
            indicesProcessed.Add(_args.IndexOf("-inspect_ei_full"));
            inspectMode = ProgramHelper.InspectionMode.EI;
        }
        if (_args.Contains("-inspect_ei_partial"))
        {
            indicesProcessed.Add(_args.IndexOf("-inspect_ei_partial"));
            inspectMode = ProgramHelper.InspectionMode.RawWithEIPreProcess;
        }
        if (_args.Contains("-inspect_raw"))
        {
            indicesProcessed.Add(_args.IndexOf("-inspect_raw"));
            inspectMode = ProgramHelper.InspectionMode.Raw;
        }
        if (_args.Contains("-inspect_mode"))
        {
            int argPos = Array.IndexOf(_args, "-inspect_mode");
            try
            {
                var mode = _args[argPos + 1];
                inspectMode = mode switch
                {
                    "2" => ProgramHelper.InspectionMode.RawWithEIPreProcess,
                    "3" => ProgramHelper.InspectionMode.EI,
                    _ => ProgramHelper.InspectionMode.Raw,
                };
            }
            catch (Exception)
            {
                Console.WriteLine("Missing arguments for -inspect_mode");
                PrintHelp();
                return null;
            }
            indicesProcessed.Add(argPos);
            indicesProcessed.Add(argPos + 1);
        }

        for (int i = 0; i < _args.Length; i++)
        {
            if (!indicesProcessed.Contains(i))
            {
                logFiles.Add(_args[i]);
                if (inspectMode != ProgramHelper.InspectionMode.NotApplicable)
                {
                    break;
                }
            }
        }

        if (inspectMode != ProgramHelper.InspectionMode.NotApplicable && logFiles.Count == 0)
        {
            inspectMode = ProgramHelper.InspectionMode.NotApplicable;
        }

        return new CommandLineOptions
        {
            LogFiles = logFiles,
            ConfigPath = configPath,
            InspectMode = inspectMode
        };
    }

    public static void PrintHelp()
    {
        Console.WriteLine("-c [config path] : use another config file");
        Console.WriteLine("-h : help");
        Console.WriteLine("-v : show current version");
        Console.WriteLine("-p : disable windows specific functions");
        Console.WriteLine("-inspect_raw : LEGACY, will launch an inspector window on the first given log file, content will be the raw data as present in the evtc. If no log files are provided, the default app will launch instead. If the parsing is faulty, application will close. Log files after the first are ignored.");
        Console.WriteLine("-inspect_ei_partial : LEGACY, will launch an inspector window on the first given log file, content will be pre-processed by ei (gadget identifications, buff formula deduction, etc). If no log files are provided, the default app will launch instead. If the parsing is faulty, application will close. Log files after the first are ignored.");
        Console.WriteLine("-inspect_ei_full : LEGACY, will launch an inspector window on the first given log file, content will be fully processed by ei (partial + custom events and agents). If no log files are provided, the default app will launch instead. If the parsing is faulty, application will close. Log files after the first are ignored.");
        Console.WriteLine("-inspect_mode [mode]: will launch an inspector window on the first given log file. If no log files are provided, the default app will launch instead. If the parsing is faulty, application will close. Log files after the first are ignored. Content will depend on given mode:");
        Console.WriteLine("     1 : content will be the raw data as present in the evtc");
        Console.WriteLine("     2 : content will be pre-processed by ei (gadget identifications, buff formula deduction, etc)");
        Console.WriteLine("     3 : content will be fully processed by ei (partial + custom events and agents)");
        Console.WriteLine("     Invalid mode will default to 1");
        Console.WriteLine("");
        Console.WriteLine("/compressor : will put the app in evtc compression mode, CLI only. Do /compressor -h to see its options. All parsing related arguments will be ignored.");
    }
}
