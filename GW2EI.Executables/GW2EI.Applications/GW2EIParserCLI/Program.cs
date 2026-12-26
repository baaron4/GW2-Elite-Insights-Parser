using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using GW2EIBuilders;
using GW2EIParserCommons;
using GW2EIParserCommons.Properties;
using GW2EIUpdater;

[assembly: CLSCompliant(false)]
namespace GW2EIParserWinForms;

internal static class Program
{
    private const int ArgFaulty = 1;
    [STAThread]
    private static async Task<int> Main(string[] args)
    {
        if (args.Contains("/compressor"))
        {
            return await GW2EIEvtcConversion.EvtcConversion.ProcessArgs(args.Where(x => x != "/compressor").ToArray());
        }
        Console.WriteLine($"{Process.GetCurrentProcess().ProcessName} {Assembly.GetEntryAssembly().GetName().Version}" + Environment.NewLine);

        // Migrate previous settings if version changed
        if (Settings.Default.Outdated)
        {
            Settings.Default.Upgrade();
            Settings.Default.Outdated = false;
        }

        // Clean up temp folder on startup
        Updater.CleanTemp();

        var logFiles = new List<string>();
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CreateSpecificCulture("en-US");
        bool batchDiscord = false;
        string pathToWatch = null;
        if (args.Length > 0)
        {

            if (args.Contains("-update"))
            {
                Console.WriteLine("Checking for a new update");
                List<string> traces = [];
                Updater.UpdateInfo? _info = Updater.CheckForUpdate("GW2EICLI.zip", traces).GetAwaiter().GetResult();
                if (_info == null)
                {
                    Console.WriteLine("Update tentative has failed, please try again later or update manually.");
                    traces.ForEach(x => Console.WriteLine(x));
                    return 0;
                }
                traces.Clear();
                Updater.UpdateInfo info = _info.Value;
                if (info.UpdateAvailable)
                {
                    Console.WriteLine("New release has been found");
                    Console.WriteLine($"Current Elite Insights version: {info.CurrentVersion}");
                    Console.WriteLine($"Latest Elite Insights version: {info.LatestVersion}");
                    Console.WriteLine($"Download Size: {info.DownloadSize}");
                    Console.WriteLine("Installing");
                    if (!Updater.DownloadAndUpdate(info, traces).GetAwaiter().GetResult())
                    {
                        traces.ForEach(x => Console.WriteLine(x));
                    }
                }
                else
                {
                    Console.WriteLine("Elite Insights is up to date.");
                }
                return 0;
            }

            if (args.Contains("-h"))
            {
                PrintHelp();
                return 0;
            }

            if (args.Contains("-v"))
            {
                Console.WriteLine($"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty}");
                return 0;
            }

            var indicesProcessed = new HashSet<int>(args.Length);
            if (args.Contains("-cache"))
            {
                ProgramHelper.APIController.WriteAPISkillsToFile(ProgramHelper.SkillAPICacheLocation);
                ProgramHelper.APIController.WriteAPIMapsToFile(ProgramHelper.MapAPICacheLocation);
                ProgramHelper.APIController.WriteAPITraitsToFile(ProgramHelper.TraitAPICacheLocation);
                ProgramHelper.APIController.WriteAPISpecsToFile(ProgramHelper.SpecAPICacheLocation);
                indicesProcessed.Add(args.IndexOf("-cache"));
            }

            if (args.Contains("-schema"))
            {
                JSONBuilder.CreateJSONSchema(ProgramHelper.JSONSchemaLocation);
                indicesProcessed.Add(args.IndexOf("-schema"));
            }

            if (args.Contains("-populate_from"))
            {
                int argPos = Array.IndexOf(args, "-populate_from");
                try
                {
                    var addPath = args[argPos + 1];
                    var duration = long.Parse(args[argPos + 2]);
                    logFiles.AddRange(ProgramHelper.FetchSupportedFormatsFrom(addPath, duration, DateTime.Now));
                }
                catch (Exception)
                {
                    Console.WriteLine("Missing arguments for -populate_from");
                    PrintHelp();
                    return 1;
                }
                indicesProcessed.Add(argPos);
                indicesProcessed.Add(argPos + 1);
                indicesProcessed.Add(argPos + 2);
            }

            if (args.Contains("-discord_batch"))
            {
                batchDiscord = true;
                indicesProcessed.Add(args.IndexOf("-discord_batch"));
            }

            if (args.Contains("-watch"))
            {
                int argPos = Array.IndexOf(args, "-watch");
                try
                {
                    pathToWatch = args[argPos + 1];
                }
                catch (Exception)
                {
                    Console.WriteLine("Missing arguments for -watch");
                    PrintHelp();
                    return 1;
                }
                indicesProcessed.Add(argPos);
                indicesProcessed.Add(argPos + 1);
            }

            if (args.Contains("-c"))
            {
                int argPos = Array.IndexOf(args, "-c");
                try
                {
                    CustomSettingsManager.ReadConfig(args[argPos + 1]);
                }
                catch (Exception)
                {
                    Console.WriteLine("Missing arguments for -c");
                    PrintHelp();
                    return 1;
                }
                indicesProcessed.Add(argPos);
                indicesProcessed.Add(argPos + 1);
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (!indicesProcessed.Contains(i))
                {
                    logFiles.Add(args[i]);
                }
            }

        }
        var thisAssembly = Assembly.GetExecutingAssembly();
        var settings = CustomSettingsManager.GetProgramSettings();
        using var programHelper = new ProgramHelper(thisAssembly.GetName().Version, settings);
        if (logFiles.Count > 0 || pathToWatch != null)
        {
            using var consoleProgram = new ConsoleProgram(programHelper, batchDiscord, pathToWatch);
            return consoleProgram.ParseAll(logFiles);
        }
        else
        {
            PrintHelp();
            return ArgFaulty;
        }
    }

    static void PrintHelp()
    {
        Console.WriteLine("-c [config path] : use another config file");
        Console.WriteLine("-h : shows help and then exits");
        Console.WriteLine("-v : shows current version and then exits");
        Console.WriteLine("-watch [path to watch] : will put the application in watch mode where evtc files added to the path will be automatically parsed");
        Console.WriteLine("-populate_from [path] [duration] : evtcs inside and under path will be added to the list of logs to be parsed. Duration, in hours, is used to limit the age of the logs, 0 for infinite");
        Console.WriteLine("-discord_batch : will upload logs uploaded to dps.report to the provided discord webhook. Will do nothing without a webhook or no dps.report urls");
        Console.WriteLine("-cache : will update the API caches");
        Console.WriteLine("-schema : will generate JSON schema matching GW2EIJson.JsonLog");
        Console.WriteLine("-update : will check for the latest update available on GitHub and restart the application");
        Console.WriteLine("");
        Console.WriteLine("/compressor : will put the CLI in evtc compression mode. Do /compressor -h to see its options. All parsing related arguments will be ignored.");
    }
}
