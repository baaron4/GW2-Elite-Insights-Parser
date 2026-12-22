using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Discord;
using GW2EIBuilders;
using GW2EIDiscord;
using GW2EIDPSReport;
using GW2EIDPSReport.DPSReportJsons;
using GW2EIEvtcParser;
using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.ParsedData;
using GW2EIEvtcParser.ParserHelpers;
using GW2EIGW2API;
using GW2EIParserCommons.Exceptions;
using GW2EIWingman;
using Tracing;

[assembly: CLSCompliant(false)]
namespace GW2EIParserCommons;

public sealed class ProgramHelper : IDisposable
{
    public enum InspectionMode
    {
        EI = 0,
        Raw = 1,
        RawWithEIPreProcess = 2,
        NotApplicable,
    }

    public ProgramHelper(Version parserVersion, ProgramSettings settings)
    {
        ParserVersion = parserVersion;
        Settings = settings;
    }
    #region FORMATS
    public static IReadOnlyList<string> SupportedFormats => SupportedFileFormats.SupportedFormats;

    public static List<string> FetchSupportedFormatsFrom(string path, long duration, DateTime currentTime)
    {
        var toAdd = new List<string>();
        if (Directory.Exists(path))
        {
            foreach (string format in SupportedFormats)
            {
                try
                {
                    if (duration > 0)
                    {
                        var fileList = new DirectoryInfo(path).EnumerateFiles("*" + format, SearchOption.AllDirectories);
                        var toKeep = fileList.Where(x => (currentTime - x.CreationTime).TotalHours < duration);
                        toAdd.AddRange(toKeep.Select(x => x.FullName));
                    }
                    else
                    {
                        toAdd.AddRange(Directory.EnumerateFiles(path, "*" + format, SearchOption.AllDirectories));
                    }
                }
                catch
                {
                    // nothing to do
                }
            }
        }
        return toAdd;
    }

    public static bool IsSupportedFormat(string fileName)
    {
        return SupportedFileFormats.IsSupportedFormat(fileName);
    }

    public static bool IsCompressedFormat(string fileName)
    {
        return SupportedFileFormats.IsCompressedFormat(fileName);
    }

    public static bool IsTemporaryCompressedFormat(string fileName)
    {
        return SupportedFileFormats.IsTemporaryCompressedFormat(fileName);
    }

    public static bool IsTemporaryFormat(string fileName)
    {
        return SupportedFileFormats.IsTemporaryFormat(fileName);
    }
    #endregion FORMATS

    internal static readonly HTMLAssets htmlAssets = new();

    public readonly ProgramSettings Settings;
    private readonly Version ParserVersion;

    private static readonly UTF8Encoding NoBOMEncodingUTF8 = new(false);

    public static readonly string SkillAPICacheLocation = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "/Content/SkillList.json";
    public static readonly string MapAPICacheLocation = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "/Content/MapList.json";
    public static readonly string SpecAPICacheLocation = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "/Content/SpecList.json";
    public static readonly string TraitAPICacheLocation = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "/Content/TraitList.json";
    public static readonly string JSONSchemaLocation = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "/Content/schema.json";
    public static readonly string EILogPath = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "/Logs/";

    public static readonly GW2APIController APIController = new(SkillAPICacheLocation, SpecAPICacheLocation, TraitAPICacheLocation, MapAPICacheLocation);

    private CancellationTokenSource? RunningMemoryCheck = null;
    private bool GCExecuted = false;

    public void Dispose()
    {
        if (RunningMemoryCheck != null)
        {
            RunningMemoryCheck.Cancel();
            RunningMemoryCheck.Dispose();
            RunningMemoryCheck = null;
        }
    }
    #region SETTINGS
    public int GetMaxParallelRunning()
    {
        return Settings.GetMaxParallelRunning();
    }

    public bool HasFormat()
    {
        return Settings.HasFormat();
    }

    public bool ParseMultipleLogs()
    {
        return Settings.DoParseMultipleLogs();
    }
    public void ExecuteMemoryCheckTask()
    {
        if (Settings.MemoryLimit < 0 && RunningMemoryCheck != null)
        {
            RunningMemoryCheck.Cancel();
            RunningMemoryCheck.Dispose();
            GCExecuted = false;
            RunningMemoryCheck = null;
        }

        if (Settings.MemoryLimit < 0 || RunningMemoryCheck != null)
        {
            return;
        }

        double memoryLimit = Settings.MemoryLimit;
        if (memoryLimit == 0)
        {
            memoryLimit = (int)(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024L * 1024L)) * 0.9;
        }

        RunningMemoryCheck = new CancellationTokenSource();// Prepare task
        Task.Run(async () =>
        {
            using var proc = Process.GetCurrentProcess();

            while (true)
            {
                await Task.Delay(500).ConfigureAwait(false);
                //NOTE(Rennorb): cannot wait for GC here because this is just a task (not a thread) and we would potentially be blocking other things from happening.
                proc.Refresh();
                if (proc.PrivateMemorySize64 > Math.Max(memoryLimit, 100) * 1024L * 1024L)
                {
                    if (!GCExecuted)
                    {
                        // First try a garbage collection, if we fall here again in 500ms, kill
                        GCExecuted = true;
                        GC.Collect();
                    }
                    else
                    {
                        Environment.Exit(2);
                    }
                }
                else
                {
                    GCExecuted = false;
                }
            }

        }, RunningMemoryCheck.Token);
    }
    #endregion SETTINGS
    #region UPLOAD
    #region DISCORD
    public EmbedBuilder GetEmbedBuilder()
    {
        var builder = new EmbedBuilder();
        builder.WithAuthor("Elite Insights " + ParserVersion.ToString(), "https://github.com/baaron4/GW2-Elite-Insights-Parser/blob/master/GW2EICustomAssets/ArenaNet/LI.png?raw=true", "https://github.com/baaron4/GW2-Elite-Insights-Parser");
        return builder;
    }

    private Embed BuildEmbed(ParsedEvtcLog log, string dpsReportPermalink)
    {
        EmbedBuilder builder = GetEmbedBuilder();
        builder.WithThumbnailUrl(log.LogData.Logic.Icon);
        //
        builder.AddField("Log Duration", log.LogData.DurationString);
        //
        if (log.LogData.Logic.GetInstanceBuffs(log).Count != 0)
        {
            builder.AddField("Instance Buffs", string.Join("\n", log.LogData.Logic.GetInstanceBuffs(log).Where(x => x.AttachedPhase == log.LogData.GetMainPhase(log)).Select(x => (x.Stack > 1 ? x.Stack + " " : "") + x.Buff.Name)));
        }
        //
        /*var playerByGroup = log.PlayerList.Where(x => !x.IsFakeActor).GroupBy(x => x.Group);
        var hasGroups = playerByGroup.Count > 1;
        foreach (var group in playerByGroup)
        {
            var groupField = new List<string>();
            foreach (Player p in group)
            {
                groupField.Add(p.Character + " - " + p.Prof);
            }
            builder.AddField(hasGroups ? "Group " + group.Key : "Party Composition", String.Join("\n", groupField));
        }*/
        //
        builder.AddField("Game Data", "ARC: " + log.LogMetadata.ArcVersion + " | " + "GW2 Build: " + log.LogMetadata.GW2Build);
        //
        builder.WithTitle(log.LogData.LogName);
        //builder.WithTimestamp(DateTime.Now);
        AgentItem? pov = log.LogMetadata.PoV;
        if (pov != null)
        {
            SingleActor povActor = log.FindActor(pov);
            builder.WithFooter(povActor.Account + " - " + povActor.Spec.ToString() + "\n" + log.LogMetadata.DateStartStd + " / " + log.LogMetadata.DateEndStd, povActor.GetIcon(true));
        }
        builder.WithColor(log.LogData.GetMainPhase(log).Success ? Discord.Color.Green : Discord.Color.Red);
        if (dpsReportPermalink.Length > 0)
        {
            builder.WithUrl(dpsReportPermalink);
        }
        return builder.Build();
    }

    public delegate void BatchedDiscordTraceHandler(string message);

    public string HandleBatchedDiscordEmbed(List<ulong> ids, IReadOnlyList<OperationController> operations, BatchedDiscordTraceHandler traceHandler)
    {
        traceHandler("Discord: Sending batch to Discord");
        if (Settings.WebhookURL == null)
        {
            traceHandler("Discord: No webhook url given, batching disabled");
            return "Set a discord webhook url in settings first";
        }
        var fullDpsReportLogs = operations.Where(x => x.DPSReportLink != null && x.DPSReportLink.Contains("https") && x.BasicMetaData != null).ToList();
        if (fullDpsReportLogs.Count == 0)
        {
            traceHandler("Discord: Nothing to send");
            return "Nothing to send";
        }
        traceHandler("Discord: Sorting logs by time and splitting logs by start day");
        var fullDpsReportsLogsByDate = fullDpsReportLogs.OrderBy(x => DateTime.Parse(x.BasicMetaData!.LogStart)).GroupBy(x => DateTime.Parse(x.BasicMetaData!.LogStart).Date);
        // split the logs so that a single embed does not reach the discord embed limit and also keep a reasonable size by embed
        string message = "";
        bool start = true;
        foreach (var group in fullDpsReportsLogsByDate)
        {
            if (!start)
            {
                message += "\r\n";
            }
            start = false;
            var splitDpsReportLogs = new List<List<OperationController>>() { new() };
            message += group.Key.ToString("yyyy-MM-dd") + " - ";
            List<OperationController> curListToFill = splitDpsReportLogs.First();
            traceHandler("Discord: Splitting message to avoid reaching discord's character limit");
            foreach (OperationController controller in group)
            {
                if (curListToFill.Count < 40)
                {
                    curListToFill.Add(controller);
                }
                else
                {
                    curListToFill =
                    [
                        controller
                    ];
                    splitDpsReportLogs.Add(curListToFill);
                }
            }
            foreach (List<OperationController> dpsReportLogs in splitDpsReportLogs)
            {
                EmbedBuilder embedBuilder = GetEmbedBuilder();
                traceHandler("Discord: Creating embed for " + dpsReportLogs.Count + " logs");
                var first = DateTime.Parse(dpsReportLogs.First().BasicMetaData!.LogStart);
                var last = DateTime.Parse(dpsReportLogs.Last().BasicMetaData!.LogEnd);
                embedBuilder.WithFooter(group.Key.ToString("dd/MM/yyyy") + " - " + first.ToString("T") + " - " + last.ToString("T"));
                traceHandler("Discord: Sorting logs by category");
                dpsReportLogs.Sort((x, y) =>
                {
                    int categoryCompare = x.BasicMetaData!.LogCategory.CompareTo(y.BasicMetaData!.LogCategory);
                    if (categoryCompare == 0)
                    {
                        return DateTime.Parse(x.BasicMetaData.LogStart).CompareTo(DateTime.Parse(y.BasicMetaData.LogStart));
                    }
                    return categoryCompare;
                });
                string currentSubCategory = "";
                var embedFieldBuilder = new EmbedFieldBuilder();
                string fieldValue = "I can not be empty";
                traceHandler("Discord: Building embed body");
                foreach (OperationController controller in dpsReportLogs)
                {
                    string subCategory = controller.BasicMetaData!.LogCategory.GetSubCategoryName();
                    string toAdd = "[" + controller.BasicMetaData.LogName + "](" + controller.DPSReportLink + ") " + (controller.BasicMetaData.Success ? " :white_check_mark: " : " :x: ") + ": " + controller.BasicMetaData.LogDuration;
                    if (subCategory != currentSubCategory)
                    {
                        embedFieldBuilder.WithValue(fieldValue);
                        embedFieldBuilder = new EmbedFieldBuilder();
                        fieldValue = "";
                        embedBuilder.AddField(embedFieldBuilder);
                        embedFieldBuilder.WithName(subCategory);
                        currentSubCategory = subCategory;
                    }
                    else if (fieldValue.Length + toAdd.Length > 1024)
                    {
                        embedFieldBuilder.WithValue(fieldValue);
                        embedFieldBuilder = new EmbedFieldBuilder();
                        fieldValue = "";
                        embedBuilder.AddField(embedFieldBuilder);
                        embedFieldBuilder.WithName(subCategory);
                    }
                    else
                    {
                        fieldValue += "\r\n";
                    }
                    fieldValue += toAdd;
                }
                embedFieldBuilder.WithValue(fieldValue);
                traceHandler("Discord: Sending embed");
                try
                {
                    ids.Add(WebhookController.SendMessage(Settings.WebhookURL, embedBuilder.Build(), out string curMessage));
                    traceHandler("Discord: embed sent " + curMessage);
                    message += curMessage + " - ";
                }
                catch (Exception ex)
                {
                    traceHandler("Discord: couldn't send embed " + ex.Message);
                    message += ex.Message + " - ";
                }
            }
        }
        return message;
    }
    #endregion DISCORD
    private string[] UploadOperation(FileInfo fInfo, ParsedEvtcLog originalLog, OperationController originalController)
    {
        //Upload Process
        string[] uploadresult = ["", ""];
        if (originalController.FileSize > originalLog.ParserSettings.TooBigLimit)
        {
            return uploadresult;
        }
        byte[] fileBytes = [];
        string fileName = fInfo.Name;
        if (Settings.UploadToDPSReports || Settings.UploadToWingman)
        {
            (fileBytes, fileName) = FileFormatsUtils.SupportedEvtcFileToZipBytes(fInfo);
        }
        if (Settings.UploadToDPSReports)
        {
            originalController.DPSReportUploadTentative = true;
            originalController.UpdateProgressWithCancellationCheck("DPSReport: Uploading");
            DPSReportUploadObject? response = DPSReportController.UploadUsingEI(fileBytes, fileName, str => originalController.UpdateProgress("DPSReport: " + str), Settings.DPSReportUserToken,
            originalLog.ParserSettings.AnonymousPlayers,
            originalLog.ParserSettings.DetailedWvWParse);
            uploadresult[0] = response != null ? response.Permalink ?? "Upload process failed" : "Upload process failed";
            originalController.DPSReportUploadFailed = !(response != null && response.Permalink != null);
            originalController.UpdateProgressWithCancellationCheck("DPSReport: " + uploadresult[0]);
            /*
            if (Properties.Settings.Default.UploadToWingman)
            {
                if (isWingmanCompatible)
                {
                    traces.Add("Uploading to Wingman using DPSReport url");
                    WingmanController.UploadToWingmanUsingImportLogQueued(uploadresult[0], traces, ParserVersion);
                }
                else
                {
                    traces.Add("Can not upload to Wingman using DPSReport url: unsupported log");
                }
            }
            */
        }
        if (Settings.UploadToWingmanInternal)
        {
            originalController.WingmanUploadTentative = true;
            if (originalLog.ParserSettings.AnonymousPlayers)
            {
                originalController.WingmanUploadRefused = true;
                originalController.UpdateProgressWithCancellationCheck("Wingman: players and accounts have been anonymized, log not supported");
            }
            else
            {
                string accName = originalLog.LogMetadata.PoV != null ? originalLog.LogMetadata.PoVAccount : "-";
                var creationTime = new DateTimeOffset(fInfo.CreationTime).ToUnixTimeSeconds();
                if (WingmanController.CheckUploadPossible(fileBytes.Length, fileName, creationTime, accName, originalLog.LogData.TriggerID, str => originalController.UpdateProgress("Wingman: " + str)))
                {
                    try
                    {
                        var expectedSettings = new EvtcParserSettings(Settings.CustomTooShort, Settings.CustomTooBig)
                        {
                            AnonymousPlayers = Settings.Anonymous,
                            SkipFailedTries = Settings.SkipFailedTries,
                            ComputeCast = true,
                            ComputeCombatReplay = true,
                            ComputeMechanics = true,
                            ComputePhases = true,
                            DetailedWvWParse = Settings.DetailledWvW,
                            ParseExtensions = true,
                            ComputeDamageModifiers = true,
                            ComputeBuff = true,
                            ComputeDamage = true,
                        };
                        ParsedEvtcLog logToUse = originalLog;
                        var originalSettings = originalLog.ParserSettings;
                        if (originalSettings.ComputeDamageModifiers != expectedSettings.ComputeDamageModifiers ||
                            originalSettings.ComputeCombatReplay != expectedSettings.ComputeCombatReplay ||
                            originalSettings.ComputePhases != expectedSettings.ComputePhases ||
                            originalSettings.ComputeDamage != expectedSettings.ComputeDamage ||
                            originalSettings.ComputeBuff != expectedSettings.ComputeBuff ||
                            originalSettings.ComputeCast != expectedSettings.ComputeCast ||
                            originalSettings.ComputeMechanics != expectedSettings.ComputeMechanics ||
                            originalSettings.ParseExtensions != expectedSettings.ParseExtensions)
                        {
                            // We need to create a parser that matches Wingman's expected settings
                            var parser = new EvtcParser(expectedSettings, APIController);
                            originalController.UpdateProgressWithCancellationCheck("Wingman: Setting mismatch, creating a new ParsedEvtcLog, this will extend total processing duration if file generation is also requested");
                            logToUse = parser.ParseLog(originalController, fInfo, out ParsingFailureReason? failureReason, !Settings.SingleThreaded)!;
                        }

                        byte[] jsonFile, htmlFile;
                        originalController.UpdateProgressWithCancellationCheck("Wingman: Creating JSON");
                        var uploadResult = new UploadResults();
                        {
                            var ms = new MemoryStream();
                            var builder = new JSONBuilder(logToUse, new JSONBuilderSettings(), ParserVersion, uploadResult);

                            builder.CreateJSON(ms, false);

                            jsonFile = ms.ToArray();
                        }

                        originalController.UpdateProgressWithCancellationCheck("Wingman: Creating HTML");
                        {
                            var ms = new MemoryStream();
                            var sw = new StreamWriter(ms, NoBOMEncodingUTF8);
                            var builder = new HTMLBuilder(logToUse, new HTMLBuilderSettings(), htmlAssets, ParserVersion, uploadResult);

                            builder.CreateHTML(sw, null);
                            sw.Close();
                            htmlFile = ms.ToArray();
                        }

                        if (logToUse != originalLog)
                        {
                            originalController.UpdateProgressWithCancellationCheck("Wingman: new ParsedEvtcLog processing completed");
                        }

                        originalController.UpdateProgressWithCancellationCheck("Wingman: Preparing upload");

                        string result = logToUse.LogData.GetMainPhase(logToUse).Success ? "kill" : "fail";
                        originalController.WingmanUploadFailed = !WingmanController.UploadProcessed(fileBytes, fileName, accName, jsonFile, htmlFile, $"_{logToUse.LogData.Logic.Extension}_{result}", str => originalController.UpdateProgress("Wingman: " + str), ParserVersion);
                    }
                    catch (Exception e)
                    {
                        originalController.WingmanUploadFailed = true;
                        originalController.UpdateProgressWithCancellationCheck("Wingman: Operation failed " + e.Message);
                    }
                }
                else
                {
                    originalController.WingmanUploadRefused = true;
                    originalController.UpdateProgressWithCancellationCheck("Wingman: Upload is not possible, unsupported log, log already uploaded or wingman is down");
                }
            }
            originalController.UpdateProgressWithCancellationCheck("Wingman: Operation completed");

        }
        return uploadresult;
    }
    #endregion UPLOAD
    public EvtcLog? ParseLogForInspection(OperationController operation, InspectionMode inspectMode)
    {
        System.Globalization.CultureInfo before = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture =
                new System.Globalization.CultureInfo("en-US");
        operation.Reset();
        try
        {
            if (inspectMode == InspectionMode.NotApplicable)
            {
                throw new InvalidOperationException("ParseLogForInspection must have a valid inspection mode");
            }
            operation.Start();
            var fInfo = new FileInfo(operation.InputFile);

            var parser = new EvtcParser(new EvtcParserSettings(
                                            Settings.CustomTooShort,
                                            Settings.CustomTooBig)
            {
                AnonymousPlayers = false,
                SkipFailedTries = false,
                ComputePhases = false,
                ComputeCombatReplay = false,
                ComputeDamageModifiers = false,
                ComputeDamage = false,
                ParseExtensions = true,
                ComputeCast = false,
                ComputeBuff = false,
                ComputeMechanics = false,
                DetailedWvWParse = true,
            },
                                        APIController);
            ParsingFailureReason? failureReason;
            EvtcLog? inspectLog = inspectMode switch
            {
                InspectionMode.EI => parser.ParseLog(operation, fInfo, out failureReason, false),
                InspectionMode.RawWithEIPreProcess => parser.ParseRawLog(operation, fInfo, out failureReason, true),
                _ => parser.ParseRawLog(operation, fInfo, out failureReason, false),
            };
            failureReason?.Throw();
            return inspectLog;
        }
        catch (Exception ex)
        {
            throw new ProgramException(ex);
        }
        finally
        {
            operation.Stop();
            Thread.CurrentThread.CurrentCulture = before;
        }
    }
    public void DoWork(OperationController operation)
    {
        System.Globalization.CultureInfo before = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture =
                new System.Globalization.CultureInfo("en-US");
        operation.Reset();
        try
        {
            operation.Start();
            var fInfo = new FileInfo(operation.InputFile);

            var parser = new EvtcParser(new EvtcParserSettings(
                                            Settings.CustomTooShort,
                                            Settings.CustomTooBig)
            {
                AnonymousPlayers = Settings.Anonymous,
                SkipFailedTries = Settings.SkipFailedTries,
                ComputePhases = Settings.ComputePhases,
                ComputeCombatReplay = Settings.ComputeCombatReplay,
                ComputeDamageModifiers = Settings.ComputeDamageModifiers,
                ParseExtensions = Settings.ParseExtensions,
                ComputeBuff = Settings.ComputeBuff,
                ComputeDamage = Settings.ComputeDamage,
                ComputeCast = Settings.ComputeCast,
                ComputeMechanics = Settings.ComputeMechanics,
                DetailedWvWParse = Settings.DetailledWvW,
            },
                                        APIController);

            //Process evtc here
            ParsedEvtcLog? log = parser.ParseLog(operation, fInfo, out var failureReason, !Settings.SingleThreaded && HasFormat());
            failureReason?.Throw();
            operation.BasicMetaData = new OperationController.OperationBasicMetaData(log!);
            string[] uploadStrings = UploadOperation(fInfo, log!, operation);
            if (uploadStrings[0].Contains("https"))
            {
                operation.DPSReportLink = uploadStrings[0];
                if (Settings.SendEmbedToWebhook)
                {
                    if (Settings.SendSimpleMessageToWebhook)
                    {
                        WebhookController.SendMessage(Settings.WebhookURL, uploadStrings[0], out string message);
                        operation.UpdateProgressWithCancellationCheck("Webhook: " + message);
                    }
                    else
                    {
                        WebhookController.SendMessage(Settings.WebhookURL, BuildEmbed(log!, uploadStrings[0]), out string message);
                        operation.UpdateProgressWithCancellationCheck("Webhook: " + message);
                    }
                }
            }
            //Creating File
            GenerateFiles(log!, operation, uploadStrings, fInfo);
        }
        catch (Exception ex)
        {
            throw new ProgramException(ex);
        }
        finally
        {
            operation.Stop();
            Thread.CurrentThread.CurrentCulture = before;
        }
    }
    #region OUTPUTS

    private enum CompressionFormat
    {
        GZIP,
        Brotli
    }

    private static void CompressFile(string file, CompressionFormat format, MemoryStream str, OperationController operation)
    {
        // Create the compressed file.
        byte[] data = str.ToArray();
        string outputFile;
        switch (format)
        {
            case CompressionFormat.GZIP:
                outputFile = file + ".gz";
                using (FileStream outFile =
                            File.Create(outputFile))
                {
                    using var CompressGzip =
                        new GZipStream(outFile,
                        CompressionMode.Compress);
                    // Copy the source file into 
                    // the compression stream.
                    CompressGzip.Write(data, 0, data.Length);
                }
                break;
            case CompressionFormat.Brotli:
            default:
                outputFile = file + ".br";
                using (FileStream outFile =
                            File.Create(outputFile))
                {
                    using var CompressBr =
                        new BrotliStream(outFile, CompressionLevel.Optimal);
                    // Copy the source file into 
                    // the compression stream.
                    CompressBr.Write(data, 0, data.Length);
                }
                break;
        }
        operation.AddFile(outputFile);
    }

    private DirectoryInfo GetSaveDirectory(FileInfo fInfo)
    {
        //save location
        DirectoryInfo? saveDirectory;
        if (Settings.SaveAtOut || string.IsNullOrWhiteSpace(Settings.OutLocation) || string.IsNullOrEmpty(Settings.OutLocation))
        {
            //Default save directory
            saveDirectory = fInfo.Directory;
            if (saveDirectory == null || !saveDirectory.Exists)
            {
                throw new InvalidOperationException("Save directory does not exist");
            }
        }
        else
        {
            if (!Directory.Exists(Settings.OutLocation))
            {
                throw new InvalidOperationException("Save directory does not exist");
            }
            saveDirectory = new DirectoryInfo(Settings.OutLocation);
        }
        return saveDirectory;
    }

    public void GenerateTraceFile(OperationController operation)
    {
        if (Settings.SaveOutTrace)
        {
            var fInfo = new FileInfo(operation.InputFile);

            string fName = Path.GetFileNameWithoutExtension(fInfo.FullName);
            if (!fInfo.Exists)
            {
                fInfo = new FileInfo(AppDomain.CurrentDomain.BaseDirectory);
            }

            DirectoryInfo saveDirectory = GetSaveDirectory(fInfo);

            string outputFile = Path.Combine(saveDirectory.FullName, $"{fName}.log");
            operation.AddOpenableLogTraceFile(outputFile);
            using (var fs = new FileStream(outputFile, FileMode.Create, FileAccess.Write))
            using (var sw = new StreamWriter(fs))
            {
                operation.WriteLogMessages(sw);
            }
            operation.OutLocation = saveDirectory.FullName;
        }
    }

    private void GenerateFiles(ParsedEvtcLog log, OperationController operation, string[] uploadStrings, FileInfo fInfo)
    {
        using var _t = new AutoTrace("Generate files");
        operation.UpdateProgressWithCancellationCheck("Program: Creating File(s)");

        DirectoryInfo saveDirectory = GetSaveDirectory(fInfo);

        string resultStr;
        string resultSuffix;
        if (log.LogData.GetMainPhase(log).Success)
        {
            if (log.LogData.IsInstance)
            {
                resultSuffix = "success";
                resultStr = "successful";
            }
            else
            {
                resultSuffix = "kill";
                resultStr = "killed";
            }
        }
        else
        {
            resultSuffix = "fail";
            resultStr = "failed";
        }
        string logLengthTerm = Settings.AddDuration ? "_" + (log.LogData.LogDuration / 1000).ToString() + "s" : "";
        string PoVClassTerm = Settings.AddPoVProf && log.LogMetadata.PoV != null ? "_" + log.LogMetadata.PoV.Spec.ToString().ToLower(System.Globalization.CultureInfo.CurrentCulture) : "";
        string fName = Path.GetFileNameWithoutExtension(fInfo.FullName);
        fName = $"{fName}{PoVClassTerm}_{log.LogData.Logic.Extension}{logLengthTerm}_{resultSuffix}";

        var uploadResults = new UploadResults(uploadStrings[0]);
        operation.OutLocation = saveDirectory.FullName;
        if (Settings.SaveOutHTML)
        {
            using var _t1 = new AutoTrace("Generate HTML");
            operation.UpdateProgressWithCancellationCheck("Program: Creating HTML");
            string outputFile = Path.Combine(saveDirectory.FullName, $"{fName}.html");
            operation.AddOpenableFile(outputFile);
            using (var fs = new FileStream(outputFile, FileMode.Create, FileAccess.Write))
            using (var sw = new StreamWriter(fs))
            {
                var builder = new HTMLBuilder(log,
                    new HTMLBuilderSettings(
                        Settings.HtmlExternalScriptsPath,
                        Settings.HtmlExternalScriptsCdn
                    )
                    {
                        CompressJson = Settings.HtmlCompressJson || log.LogData.IsInstance,
                        ExternalHTMLScripts = Settings.HtmlExternalScripts,
                        HTMLLightTheme = Settings.LightTheme,
                    }, htmlAssets, ParserVersion, uploadResults);
                builder.CreateHTML(sw, saveDirectory.FullName);
            }
            operation.UpdateProgressWithCancellationCheck("Program: HTML created");
        }
        if (Settings.SaveOutCSV)
        {
            using var _t1 = new AutoTrace("Generate CSV");
            operation.UpdateProgressWithCancellationCheck("Program: Creating CSV");
            string outputFile = Path.Combine(
                saveDirectory.FullName,
                $"{fName}.csv"
            );
            operation.AddOpenableFile(outputFile);
            var builder = new CSVBuilder(log, new CSVSettings(","), ParserVersion, uploadResults);
            using (var fs = new FileStream(outputFile, FileMode.Create, FileAccess.Write))
            using (var sw = new StreamWriter(fs, Encoding.GetEncoding(1252)))
            {
                builder.CreateCSV(sw);
            }
            operation.UpdateProgressWithCancellationCheck("Program: CSV created");
        }
        if (Settings.SaveOutJSON)
        {
            var builder = new JSONBuilder(log, new JSONBuilderSettings() { TimelineArrays = Settings.RawTimelineArrays }, ParserVersion, uploadResults);
            if (Settings.SaveOutJSON)
            {
                using var _t1 = new AutoTrace("Generate JSON");
                operation.UpdateProgressWithCancellationCheck("Program: Creating JSON");
                string outputFile = Path.Combine(saveDirectory.FullName, $"{fName}.json");

                using Stream str = Settings.CompressRaw || log.LogData.IsInstance
                    ? new MemoryStream()
                    : new FileStream(outputFile, FileMode.Create, FileAccess.Write);

                builder.CreateJSON(str, Settings.IndentJSON);

                if (str is MemoryStream msr)
                {
                    CompressFile(outputFile, Settings.CompressRawFormat == "gzip" ? CompressionFormat.GZIP : CompressionFormat.Brotli, msr, operation);
                    operation.UpdateProgressWithCancellationCheck("Program: JSON compressed");
                }
                else
                {
                    operation.AddFile(outputFile);
                }

                operation.UpdateProgressWithCancellationCheck("Program: JSON created");
            }
        }
        operation.UpdateProgressWithCancellationCheck($"Completed for {resultStr} {log.LogData.Logic.Extension}");
    }
    #endregion OUTPUTS
}
