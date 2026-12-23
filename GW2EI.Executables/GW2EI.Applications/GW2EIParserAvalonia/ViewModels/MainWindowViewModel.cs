using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using GW2EIEvtcParser;
using GW2EIParserAvalonia.Services;
using GW2EIParserAvalonia.Views;
using GW2EIParserCommons;
using GW2EIParserCommons.Exceptions;
using GW2EIUpdater;

namespace GW2EIParserAvalonia.ViewModels;

internal sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{

#if WINDOWS
    internal const string AssetName = "GW2EI-win-x64.zip";
#elif OSX
    internal const string AssetName = "GW2EI-osx-x64.zip";
#elif OSX_Arm
    internal const string AssetName = "GW2EI-osx-arm64.zip";
#elif LINUX_ARM
    internal const string AssetName = "GW2EI-linux-arm64.zip";
#elif LINUX
    internal const string AssetName = "GW2EI-linux-x64.zip";
#else
    internal const string AssetName = "GW2EI-all.zip";
#endif

    [ObservableProperty]
    public partial ObservableCollection<LogFileViewModel> LogFiles { get; set; } = [];

    [ObservableProperty]
    public partial LogFileViewModel? SelectedLogFile { get; set; }

    [ObservableProperty]
    public partial string QueueStatus { get; set; } = "Waiting";

    [ObservableProperty]
    public partial bool ParseEnabled { get; set; } = false;

    [ObservableProperty]
    public partial bool CancelAllEnabled { get; set; } = false;

    [ObservableProperty]
    public partial bool ClearAllEnabled { get; set; } = false;

    [ObservableProperty]
    public partial bool ClearUncompletedEnabled { get; set; } = false;

    [ObservableProperty]
    public partial bool DiscordBatchEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool CheckUpdatesEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool SettingsEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool AutoDiscordBatch { get; set; }

    [ObservableProperty]
    public partial string WatchingDirectory { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool WatchingDirectoryVisible { get; set; }

    [ObservableProperty]
    public partial bool LogTracesVisible { get; set; }

    [ObservableProperty]
    public partial string Version { get; set; } = string.Empty;

    private readonly List<ulong> _currentDiscordMessageIDs = [];
    private readonly ParserService _parserService;
    private readonly Queue<LogFileViewModel> _logQueue = new();
    private readonly Stack<List<(int Index, LogFileViewModel LogFile)>> _deletedLogFiles = new();
    private readonly HashSet<LogFileViewModel> _restoreAfterCancel = [];
    private readonly IApplicationTrace _trace;
    private int _runningCount;
    public ProgramSettings Settings { get; }
    public SettingsViewModel SettingsViewModel { get; }
    public bool AnyRunning => _runningCount > 0;

    public MainWindowViewModel(IApplicationTrace trace, CommandLineOptions? commandLineOptions)
    {
        _trace = trace;

        Settings = CustomSettingsManager.GetProgramSettings();
        _parserService = new ParserService(Settings);

        SettingsViewModel = new SettingsViewModel(Settings);
        SettingsViewModel.LoadFromSettings();
        SettingsViewModel.PropertyChanged += SettingsViewModel_SettingsApplied;

        AutoDiscordBatch = SettingsViewModel.AutoDiscordBatch;
        LogTracesVisible = SettingsViewModel.SaveOutTrace;

        Version = $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty}";

        if (commandLineOptions != null && commandLineOptions.LogFiles.Count > 0)
        {
            foreach (var file in commandLineOptions.LogFiles)
            {
                AddFile(file);
            }
        }

        UpdateWatchDirectory();
        UpdateButtonStates();
        UpdaterInitialCheck();
    }

    private void SettingsViewModel_SettingsApplied(object? sender, EventArgs e)
    {
        SettingsViewModel.ApplyToSettings();
        AutoDiscordBatch = SettingsViewModel.AutoDiscordBatch;
        LogTracesVisible = SettingsViewModel.SaveOutTrace;

        UpdateWatchDirectory();
    }

    public void AddFile(string path)
    {
        if (LogFiles.Any(x => string.Equals(x.InputFilePath, path, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var logFileViewModel = new LogFileViewModel(path);
        if (!logFileViewModel.Operation.EvtcFile.IsValidFormat)
        {
            return;
        }

        logFileViewModel.ParseRequested += LogFile_ParseRequested;
        logFileViewModel.ReParseRequested += LogFile_ParseRequested;
        logFileViewModel.PendingCancellationRequested += LogFile_PendingCancellationRequested;
        logFileViewModel.RemoveRequested += LogFile_RemoveRequested;
        logFileViewModel.InspectLogRequested += LogFile_InspectLogRequested;

        LogFiles.Add(logFileViewModel);
        UpdateQueueStatus();
        _trace.Add("UI: Added " + logFileViewModel.InputFilePath);

        ParseEnabled = !AnyRunning;
        ClearAllEnabled = true;
        ClearUncompletedEnabled = LogFiles.Any(x => x.State == OperationState.UnComplete);

        if (SettingsViewModel.AutoParse)
        {
            QueueOrRunOperation(logFileViewModel);
        }
        UpdateButtonStates();
    }

    private void LogFile_ParseRequested(object? sender, EventArgs e)
    {
        if (sender is LogFileViewModel logFile)
        {
            QueueOrRunOperation(logFile);
        }
    }

    public void ParseAll()
    {
        _logQueue.Clear();

        if (LogFiles.Count == 0)
        {
            return;
        }

        UpdateButtonStates();

        foreach (var logFile in LogFiles)
        {
            if (logFile.Operation.IsIdle)
            {
                QueueOrRunOperation(logFile);
            }
        }
    }

    public void CancelAll()
    {
        var queued = new HashSet<LogFileViewModel>(_logQueue);

        _logQueue.Clear();

        foreach (var logFile in LogFiles)
        {
            if (logFile.IsRunning)
            {
                logFile.Operation.ToCancelState();
                UpdateQueueStatus();
            }
            else if (logFile.IsIdleOrPending && queued.Contains(logFile))
            {
                logFile.Operation.ToReadyState();
                UpdateQueueStatus();
            }
        }

        UpdateButtonStates();
    }

    public void ClearAll()
    {
        _logQueue.Clear();

        var deleted = new List<(int Index, LogFileViewModel LogFile)>();

        for (var i = LogFiles.Count - 1; i >= 0; i--)
        {
            var logFile = LogFiles[i];

            if (logFile.IsRunning)
            {
                deleted.Add((i, logFile));
                logFile.Operation.ToCancelAndClearState();
                UpdateQueueStatus();
            }
            else if (logFile.IsIdleOrPending)
            {
                deleted.Add((i, logFile));
                LogFiles.RemoveAt(i);
                UpdateQueueStatus();
            }
        }

        PushDeletedLogFiles(deleted);

        if (deleted.Any(x => ReferenceEquals(x.LogFile, SelectedLogFile)))
        {
            SelectedLogFile = null;
        }

        UpdateButtonStates();
    }

    public void ClearUncompleted()
    {
        var deleted = new List<(int Index, LogFileViewModel LogFile)>();

        for (var i = LogFiles.Count - 1; i >= 0; i--)
        {
            var logFile = LogFiles[i];

            if (logFile.State == OperationState.UnComplete)
            {
                deleted.Add((i, logFile));
                LogFiles.RemoveAt(i);
            }
        }

        PushDeletedLogFiles(deleted);

        if (deleted.Any(x => ReferenceEquals(x.LogFile, SelectedLogFile)))
        {
            SelectedLogFile = null;
        }

        UpdateQueueStatus();
        UpdateButtonStates();
    }

    public void AddFilesFromDirectory(string path)
    {
        var files = ProgramHelper.FetchSupportedFormatsFrom(path, SettingsViewModel.PopulateHourLimit, DateTime.Now);

        foreach (var file in files)
        {
            AddFile(file);
        }
    }

    public void UpdateWatchDirectory()
    {
        if (SettingsViewModel.AutoAdd && Directory.Exists(SettingsViewModel.AutoAddPath))
        {
            WatchingDirectory = $"Watching for log files in '{SettingsViewModel.AutoAddPath}'";
            WatchingDirectoryVisible = true;

            _trace.Add("Settings: Updated watch directory to " + SettingsViewModel.AutoAddPath);
        }
        else
        {
            WatchingDirectory = string.Empty;
            WatchingDirectoryVisible = false;
        }
    }

    public void HandleCreatedFile(string path)
    {
        if (!ProgramHelper.IsSupportedFormat(path))
        {
            return;
        }

        _ = AddDelayed(path);
    }

    public void HandleRenamedFile(string oldPath, string newPath)
    {
        if (ProgramHelper.IsTemporaryCompressedFormat(oldPath) && ProgramHelper.IsCompressedFormat(newPath))
        {
            _trace.Add("File Watcher: renamed " + oldPath + " to " + newPath);
            _ = AddDelayed(newPath);
        }
        else if (ProgramHelper.IsTemporaryFormat(oldPath) && ProgramHelper.IsSupportedFormat(newPath))
        {
            _trace.Add("File Watcher: adding " + newPath);
            _ = AddDelayed(newPath);
        }
    }

    private async Task AddDelayed(string path)
    {
        await Task.Delay(3000);

        if (File.Exists(path))
        {
            _trace.Add("File Watcher: adding " + path);
            AddFile(path);
        }
    }

    private void QueueOrRunOperation(LogFileViewModel logFile)
    {
        if (!AnyRunning || (_parserService.ParseMultipleLogs() && _runningCount < _parserService.GetMaxParallelRunning()))
        {
            _ = RunOperationAsync(logFile);
        }
        else
        {
            _logQueue.Enqueue(logFile);
            logFile.Operation.ToPendingState();
            UpdateQueueStatus();
        }
        UpdateButtonStates();
    }

    private async Task RunOperationAsync(LogFileViewModel logFile)
    {
        _parserService.ExecuteMemoryCheckTask();
        _runningCount++;

        logFile.Operation.ToQueuedState();
        UpdateQueueStatus();
        _trace.Add("Operation: Queued " + logFile.InputFilePath);

        try
        {
            await _parserService.ParseAsync(logFile.Operation, () =>
            {
                UpdateQueueStatus();
                _trace.Add("Operation: Parsing " + logFile.InputFilePath);
            });

            if (logFile.State != OperationState.ClearOnCancel)
            {
                logFile.Operation.ToCompleteState();
                _trace.Add("Operation: Parsed " + logFile.InputFilePath);
            }
        }
        catch (OperationCanceledException)
        {
            logFile.Operation.UpdateProgress("Program: Operation Aborted");
            if (logFile.State != OperationState.ClearOnCancel)
            {
                logFile.Operation.ToUnCompleteState(OperationController.FailureReason.User);
            }
        }
        catch (Exception ex)
        {
            OperationController.FailureReason reason = OperationController.GetReasonFromException(ex);
            HandleOperationException(logFile.Operation, ex);
            if (logFile.State != OperationState.ClearOnCancel)
            {
                logFile.Operation.ToUnCompleteState(reason);
            }
        }
        finally
        {
            _runningCount--;

            if (logFile.State == OperationState.ClearOnCancel || logFile.State == OperationState.RemoveFromQueueAndClear)
            {
                if (_restoreAfterCancel.Remove(logFile))
                {
                    logFile.Operation.ToUnCompleteState(OperationController.FailureReason.User);
                }
                else
                {
                    LogFiles.Remove(logFile);
                }
            }

            UpdateQueueStatus();
            _parserService.GenerateTraceFile(logFile.Operation);

            if (logFile.State != OperationState.Complete)
            {
                logFile.Operation.ResetContent();
                UpdateQueueStatus();
            }

            RunNextOperation();
        }
    }

    private void RunNextOperation()
    {
        if (_logQueue.Count > 0 && (_parserService.ParseMultipleLogs() || !AnyRunning))
        {
            _ = RunOperationAsync(_logQueue.Dequeue());
            return;
        }

        UpdateButtonStates();
        if (!AnyRunning)
        {
            AutoUpdateDiscordBatch();
        }
    }

    private void LogFile_PendingCancellationRequested(object? sender, EventArgs e)
    {
        if (sender is not LogFileViewModel logFile)
        {
            return;
        }

        var remainingOperations = _logQueue.Where(x => !ReferenceEquals(x, logFile)).ToList();
        _logQueue.Clear();

        foreach (var operation in remainingOperations)
        {
            _logQueue.Enqueue(operation);
        }

        logFile.Operation.ToReadyState();
        UpdateQueueStatus();
    }

    private void LogFile_RemoveRequested(object? sender, EventArgs e)
    {
        if (sender is not LogFileViewModel logFile || !logFile.RemoveEnabled)
        {
            return;
        }

        int index = LogFiles.IndexOf(logFile);

        if (index < 0)
        {
            _trace.Add($"UI: Attempted to remove a log file at index {index} that is not in the list: {logFile.InputFilePath}");
            return;
        }

        List<(int Index, LogFileViewModel LogFile)> deleted = new()
        {
            (index, logFile)
        };

        PushDeletedLogFiles(deleted);
        LogFiles.RemoveAt(index);

        if (ReferenceEquals(SelectedLogFile, logFile))
        {
            SelectedLogFile = null;
        }

        UpdateQueueStatus();
        _trace.Add("UI: Removed " + logFile.InputFilePath);
        ClearAllEnabled = LogFiles.Count > 0;
        ClearUncompletedEnabled = LogFiles.Any(x => x.State == OperationState.UnComplete);
        ParseEnabled = !AnyRunning && LogFiles.Count > 0;
    }

    private void LogFile_InspectLogRequested(object? sender, EventArgs e)
    {
        if (sender is LogFileViewModel logFile)
        {
            InspectorParse(logFile);
        }
    }

    private async void InspectorParse(LogFileViewModel logFile)
    {
        try
        {
            await _parserService.InspectParseAsync(logFile.InspectorOperation, () =>
            {
                _trace.Add("Operation: Inspecting " + logFile.InputFilePath);
            });
        }
        finally
        {
            if (logFile.InspectorOperation.InspectLog != null)
            {
                var inspectorWindow = new InspectorWindow(logFile.InspectorOperation.InspectLog, _trace);
                inspectorWindow.Show();
            }
            else
            {
                var errorMessageWindow = new MessageWindow("Inspection not possible", _trace);
                errorMessageWindow.Show();
            }
        }

    }

    public async Task<string> SendAllToDiscordAsync()
    {
        _trace.Add("UI: Manual Discord Batch");

        DiscordBatchEnabled = false;

        try
        {
            var operations = LogFiles.Select(x => (OperationController)x.Operation).ToList();

            return await Task.Run(() =>
                _parserService.HandleBatchedDiscordEmbed([], operations, _trace.Add));
        }
        finally
        {
            DiscordBatchEnabled = !AnyRunning;
        }
    }

    private void AutoUpdateDiscordBatch()
    {
        if (!AutoDiscordBatch)
        {
            return;
        }
        try
        {
            _trace.Add("Discord: Auto update Discord Batch");
            var operations = LogFiles.Select(x => (OperationController)x.Operation).ToList();
            _parserService.HandleBatchedDiscordEmbed(_currentDiscordMessageIDs, operations, _trace.Add);
        }
        catch (Exception ex)
        {
            _trace.Add("Discord: Auto update Discord Batch failed " + ex.Message);
        }
    }

    private void UpdaterInitialCheck()
    {
#if DEBUG
        long time = 0;
#else 
        long time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
#endif
        if (time - GW2EIParserCommons.Properties.Settings.Default.UpdateLastChecked > 3600)
        {
            GW2EIParserCommons.Properties.Settings.Default.UpdateLastChecked = time;
            Task.Factory.StartNew(async () =>
            {
                List<string> traces = [];
                Updater.UpdateInfo? info = await Updater.CheckForUpdate(AssetName, traces);
                if (info != null)
                {
                    GW2EIParserCommons.Properties.Settings.Default.UpdateAvailable = info.Value.UpdateAvailable;
                    UpdateVersionLabel(info.Value.UpdateAvailable);
                }
                traces.ForEach(x => _trace.Add("Updater: " + x));
            }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        }
        UpdateVersionLabel(GW2EIParserCommons.Properties.Settings.Default.UpdateAvailable);
    }

    public void UpdateVersionLabel(bool isAvailable)
    {
        Version = isAvailable ? Version + " (Update Available)" : Version;
    }

    private void UpdateQueueStatus()
    {
        var status = new List<string>();

        var queued = LogFiles.Count(x => x.State is OperationState.Pending or OperationState.Queued);
        var parsing = LogFiles.Count(x => x.State == OperationState.Parsing);
        var completed = LogFiles.Count(x => x.State == OperationState.Complete);

        if (queued > 0)
        {
            status.Add($"{queued} log(s) queued");
        }
        if (parsing > 0)
        {
            status.Add($"{parsing} log(s) parsing");
        }
        if (completed > 0)
        {
            status.Add($"{completed} log(s) completed");
        }

        QueueStatus = status.Count > 0 ? string.Join(", ", status) : "Waiting";
    }

    private void UpdateButtonStates()
    {
        bool hasLogs = LogFiles.Count > 0;
        bool hasUncompleted = LogFiles.Any(x => x.State == OperationState.UnComplete);
        bool running = AnyRunning;
        bool queued = _logQueue.Count > 0;

        ParseEnabled = hasLogs && !running;
        CancelAllEnabled = running || queued;
        ClearAllEnabled = hasLogs;
        ClearUncompletedEnabled = hasUncompleted;

        DiscordBatchEnabled = !running;
        CheckUpdatesEnabled = !running;
    }

    private static void HandleOperationException(OperationController operation, Exception exception)
    {
        if (exception is not ProgramException)
        {
            operation.UpdateProgress("Program: something terrible has happened");
        }

        if (exception is OperationCanceledException)
        {
            operation.UpdateProgress("Program: operation Aborted");
            return;
        }

        var finalException = ParserHelper.GetFinalException(exception);

        operation.UpdateProgress("Program: " + finalException.Source);
        operation.UpdateProgress("Program: " + finalException.StackTrace);
        operation.UpdateProgress("Program: " + finalException.TargetSite);
        operation.UpdateProgress("Program: " + finalException.Message);
    }

    public void Dispose()
    {
        _parserService.Dispose();
    }

    public void RemoveSelectedLog()
    {
        if (SelectedLogFile is not LogFileViewModel logFile || !logFile.RemoveEnabled)
        {
            return;
        }

        LogFile_RemoveRequested(logFile, EventArgs.Empty);
    }

    public void UnfocusSelectedLog()
    {
        SelectedLogFile = null;
    }

    public void UndoDelete()
    {
        if (_deletedLogFiles.Count == 0)
        {
            return;
        }

        var deleted = _deletedLogFiles.Pop();

        foreach (var (index, logFile) in deleted)
        {
            if (LogFiles.Contains(logFile))
            {
                if (logFile.State is OperationState.ClearOnCancel or OperationState.RemoveFromQueueAndClear)
                {
                    _restoreAfterCancel.Add(logFile);
                }

                continue;
            }

            if (LogFiles.Any(x => string.Equals(x.InputFilePath, logFile.InputFilePath, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (logFile.State is OperationState.ClearOnCancel or OperationState.RemoveFromQueueAndClear)
            {
                logFile.Operation.ToUnCompleteState(OperationController.FailureReason.User);
            }

            logFile.ParseRequested -= LogFile_ParseRequested;
            logFile.ReParseRequested -= LogFile_ParseRequested;
            logFile.PendingCancellationRequested -= LogFile_PendingCancellationRequested;
            logFile.RemoveRequested -= LogFile_RemoveRequested;
            logFile.InspectLogRequested -= LogFile_InspectLogRequested;
            logFile.ParseRequested += LogFile_ParseRequested;
            logFile.ReParseRequested += LogFile_ParseRequested;
            logFile.PendingCancellationRequested += LogFile_PendingCancellationRequested;
            logFile.RemoveRequested += LogFile_RemoveRequested;
            logFile.InspectLogRequested += LogFile_InspectLogRequested;

            LogFiles.Insert(Math.Min(index, LogFiles.Count), logFile);
            _trace.Add("UI: Restored " + logFile.InputFilePath);
        }

        UpdateQueueStatus();
        UpdateButtonStates();
    }

    private void PushDeletedLogFiles(List<(int Index, LogFileViewModel LogFile)> deleted)
    {
        if (deleted.Count > 0)
        {
            _deletedLogFiles.Push(deleted.OrderBy(x => x.Index).ToList());
        }
    }
}
