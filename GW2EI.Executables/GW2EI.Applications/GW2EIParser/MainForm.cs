using System.Diagnostics;
using System.Runtime.Versioning;
using GW2EIDiscord;
using GW2EIEvtcParser;
using GW2EIParserCommons;
using GW2EIParserCommons.Exceptions;
using GW2EIParserCommons.Properties;
using GW2EIUpdater;

namespace GW2EIParserWinForms;

internal sealed partial class MainForm : Form
{
    private readonly SettingsForm _settingsForm;
    private readonly List<string> _logsFiles;
    private List<ulong> _currentDiscordMessageIDs = [];
    private int _runningCount = 0;
    private bool _anyRunning => _runningCount > 0;
    private readonly Queue<FormOperationController> _logQueue = new();

    private readonly string _traceFileName;

    private int _fileNameSorting = 0;

    private readonly ProgramHelper _programHelper;

    private const string AssetName = "GW2EIWinForms.zip";
    private MainForm(ProgramHelper programHelper)
    {
        _programHelper = programHelper;
        DateTime now = DateTime.Now;
        _traceFileName = ProgramHelper.EILogPath + "EILogs-" + now.Year + "-" + now.Month + "-" + now.Day + "-" + now.Hour + "-" + now.Minute + "-" + now.Second + ".txt";
        InitializeComponent();
        // Traces
        ChkApplicationTraces.Checked = Settings.Default.ApplicationTraces;
        ChkAutoDiscordBatch.Checked = Settings.Default.AutoDiscordBatch;
        NumericCustomPopulateLimit.Value = Settings.Default.PopulateHourLimit;
        _logsFiles = [];
        BtnCancelAll.Enabled = false;
        BtnParse.Enabled = false;
        UpdateWatchDirectory();
        _settingsForm = new SettingsForm(_programHelper);
        _settingsForm.SettingsClosedEvent += EnableSettingsWatcher;
        _settingsForm.SettingsLoadedEvent += LoadSettingsWatcher;
        _settingsForm.WatchDirectoryUpdatedEvent += UpdateWatchDirectoryWatcher;
        FormClosing += new FormClosingEventHandler((sender, e) => Settings.Default.Save());

        // Updater
#if DEBUG
        long time = 0;
#else 
        long time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
#endif
        if (time - Settings.Default.UpdateLastChecked > 3600)
        {
            Settings.Default.UpdateLastChecked = time;
            Task.Factory.StartNew(async () =>
            {
                List<string> traces = [];
                Updater.UpdateInfo? info = await Updater.CheckForUpdate(AssetName, traces);
                if (info != null)
                {
                    Settings.Default.UpdateAvailable = info.Value.UpdateAvailable;
                    VersionLabelUpdate(Application.ProductVersion, info.Value.UpdateAvailable);
                }
                traces.ForEach(x => AddTraceMessage("Updater: " + x));
            }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        }
        VersionLabelUpdate(Application.ProductVersion, Settings.Default.UpdateAvailable);
    }

    public MainForm(IEnumerable<string> filesArray, ProgramHelper programHelper) : this(programHelper)
    {
        Load += new EventHandler((send, e) => AddLogFiles(filesArray));
    }

    /// <summary>
    /// Adds log files to the bound data source for display in the interface
    /// </summary>
    /// <param name="filesArray"></param>
    private void AddLogFiles(IEnumerable<string> filesArray)
    {
        bool any = false;
        foreach (string file in filesArray)
        {
            var operation = new FormOperationController(file, "Ready to parse", DgvFiles, OperatorBindingSource);
            if (_logsFiles.Contains(file) || !operation.EvtcFile.IsValidFormat)
            {
                //Don't add doubles or invalid formats
                continue;
            }
            any = true;
            _logsFiles.Add(file);
            AddTraceMessage("UI: Added " + file);


            if (Settings.Default.AutoParse)
            {
                QueueOrRunOperation(operation);
            }
        }
        if (_fileNameSorting != 0)
        {
            SortDgvFiles();
        }

        BtnParse.Enabled = !_anyRunning && any;
    }
    #region FILE HANDLING
    private void _RunOperation(FormOperationController operation)
    {
        _programHelper.ExecuteMemoryCheckTask();
        _runningCount++;
        _settingsForm.ConditionalSettingDisable(_anyRunning);
        operation.ToQueuedState();
        AddTraceMessage("Operation: Queued " + operation.EvtcFile.Path);
#pragma warning disable CA2000
        var cancelTokenSource = new CancellationTokenSource();// Prepare task
#pragma warning restore CA2000
        try
        {
            Task task = Task.Run(() =>
            {
                operation.ToRunState(cancelTokenSource);
                AddTraceMessage("Operation: Parsing " + operation.EvtcFile.Path);
                _programHelper.DoWork(operation);
            }, cancelTokenSource.Token)
                .ContinueWith(t =>
                {
                    cancelTokenSource.Dispose();
                    _runningCount--;
                    AddTraceMessage("Operation: Parsed " + operation.EvtcFile.Path);
                    // Exception management
                    if (t.IsFaulted)
                    {
                        if (t.Exception != null)
                        {
                            if (t.Exception.InnerExceptions.Count > 1)
                            {
                                operation.UpdateProgress("Program: something terrible has happened");
                            }
                            else
                            {
                                Exception ex = t.Exception.InnerExceptions[0];
                                if (ex is not ProgramException)
                                {
                                    operation.UpdateProgress("Program: something terrible has happened");
                                }
                                if (ex.InnerException is OperationCanceledException)
                                {
                                    operation.UpdateProgress("Program: operation Aborted");
                                }
                                else if (ex.InnerException != null)
                                {
                                    var finalException = ParserHelper.GetFinalException(ex);
                                    operation.UpdateProgress("Program: " + finalException.Source);
                                    operation.UpdateProgress("Program: " + finalException.StackTrace);
                                    operation.UpdateProgress("Program: " + finalException.TargetSite);
                                    operation.UpdateProgress("Program: " + finalException.Message);
                                }
                            }
                        }
                        else
                        {
                            operation.UpdateProgress("Program: something terrible has happened");
                        }
                    }
                    if (operation.State == OperationState.ClearOnCancel)
                    {
                        OperatorBindingSource.Remove(operation);
                    }
                    else
                    {
                        if (t.IsFaulted)
                        {
                            OperationController.FailureReason reason = OperationController.GetReasonFromException(t.Exception);
                            operation.ToUnCompleteState(reason);
                        }
                        else if (t.IsCanceled)
                        {
                            operation.UpdateProgress("Program: operation Aborted");
                            operation.ToUnCompleteState(OperationController.FailureReason.User);
                        }
                        else if (t.IsCompleted)
                        {
                            operation.ToCompleteState();
                        }
                        else
                        {
                            operation.UpdateProgress("Program: something terrible has happened");
                            operation.ToUnCompleteState(OperationController.FailureReason.Fatal);
                        }
                    }
                    _programHelper.GenerateTraceFile(operation);
                    if (operation.State != OperationState.Complete)
                    {
                        operation.ResetContent();
                    }
                    _RunNextOperation();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        catch
        {
            cancelTokenSource.Dispose();
        }
    }

    /// <summary>
    /// Queues an operation. If the 'MultipleLogs' setting is true, operations are run asynchronously
    /// </summary>
    /// <param name="operation"></param>
    private void QueueOrRunOperation(FormOperationController operation)
    {
        BtnClearAll.Enabled = false;
        BtnParse.Enabled = false;
        BtnCancelAll.Enabled = true;
        BtnDiscordBatch.Enabled = false;
        BtnCheckUpdates.Enabled = false;
        ChkAutoDiscordBatch.Enabled = false;
        if (_programHelper.ParseMultipleLogs() && _runningCount < _programHelper.GetMaxParallelRunning())
        {
            _RunOperation(operation);
        }
        else
        {
            if (_anyRunning)
            {
                _logQueue.Enqueue(operation);
                operation.ToPendingState();
            }
            else
            {
                _RunOperation(operation);
            }
        }

    }

    /// <summary>
    /// Runs the next operation, if one is available
    /// </summary>
    private void _RunNextOperation()
    {
        if (_logQueue.Count > 0 && (_programHelper.ParseMultipleLogs() || !_anyRunning))
        {
            _RunOperation(_logQueue.Dequeue());
        }
        else
        {
            if (!_anyRunning)
            {
                BtnParse.Enabled = true;
                BtnClearAll.Enabled = true;
                BtnCancelAll.Enabled = false;
                BtnDiscordBatch.Enabled = true;
                BtnCheckUpdates.Enabled = true;
                ChkAutoDiscordBatch.Enabled = true;
                _settingsForm.ConditionalSettingDisable(_anyRunning);
                AutoUpdateDiscordBatch();
            }
        }
    }
    #endregion FILE HANDLING

    #region PARSING
    /// <summary>
    /// Invoked when the 'Parse All' button is clicked. Begins processing of all files
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnParseClick(object sender, EventArgs e)
    {
        AddTraceMessage("UI: Parse all files");
        //Clear queue before parsing all
        _logQueue.Clear();

        if (_logsFiles.Count > 0)
        {
            BtnParse.Enabled = false;
            BtnCancelAll.Enabled = true;

            foreach (FormOperationController operation in OperatorBindingSource)
            {
                if (operation.IsIdle)
                {
                    QueueOrRunOperation(operation);
                }
            }
        }
    }

    /// <summary>
    /// Invoked when the 'Cancel All' button is clicked. Cancels all pending operations
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnCancelAllClick(object sender, EventArgs e)
    {
        AddTraceMessage("UI: Cancelling all pending and ongoing parsing operations");
        //Clear queue so queued workers don't get started by any cancellations
        var operations = new HashSet<FormOperationController>(_logQueue);
        _logQueue.Clear();

        //Cancel all workers
        foreach (FormOperationController operation in OperatorBindingSource)
        {
            if (operation.IsRunning)
            {
                operation.ToCancelState();
            }
            else if (operation.IsIdleOrPending && operations.Contains(operation))
            {
                operation.ToReadyState();
            }
        }

        BtnClearAll.Enabled = true;
        BtnParse.Enabled = true;
        BtnCancelAll.Enabled = false;
        BtnDiscordBatch.Enabled = true;
        ChkAutoDiscordBatch.Enabled = true;
    }

    /// <summary>
    /// Invoked when the 'Clear All' button is clicked. Cancels pending operations and clears completed & un-started operations.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnClearAllClick(object sender, EventArgs e)
    {
        AddTraceMessage("UI: Clearing all logs");
        BtnCancelAll.Enabled = false;
        BtnParse.Enabled = false;

        //Clear the queue so that cancelled workers don't invoke queued workers
        _logQueue.Clear();
        _logsFiles.Clear();

        for (int i = OperatorBindingSource.Count - 1; i >= 0; i--)
        {
            var operation = OperatorBindingSource[i] as FormOperationController;
            if (operation.IsRunning)
            {
                operation.ToCancelAndClearState();
            }
            else if (operation.IsIdleOrPending)
            {
                OperatorBindingSource.RemoveAt(i);
            }
        }
    }

    private void BtnClearFailedClick(object sender, EventArgs e)
    {
        AddTraceMessage("UI: Clearing failed to parse logs");
        for (int i = OperatorBindingSource.Count - 1; i >= 0; i--)
        {
            var operation = OperatorBindingSource[i] as FormOperationController;
            if (operation.State == OperationState.UnComplete)
            {
                OperatorBindingSource.RemoveAt(i);
            }
        }
    }
    #endregion PARSING

    #region FILES UI
    /// <summary>
    /// Invoked when a file is dropped onto the datagridview
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void DgvFilesDragDrop(object sender, DragEventArgs e)
    {
        string[] filesArray = (string[])e.Data.GetData(DataFormats.FileDrop, false);
        AddLogFiles(filesArray);
    }

    /// <summary>
    /// Invoked when a dragged file enters the data grid view
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void DgvFilesDragEnter(object sender, DragEventArgs e)
    {
        e.Effect = DragDropEffects.All;
    }

    private void SortDgvFiles()
    {
        if (_fileNameSorting == 0)
        {
            _fileNameSorting = 1;
        }
        var auxList = new List<FormOperationController>();
        foreach (FormOperationController val in OperatorBindingSource)
        {
            auxList.Add(val);
        }
        auxList.Sort((form1, form2) =>
        {
            string right = form2.EvtcFile.Name;
            string left = form2.EvtcFile.Name;
            return _fileNameSorting * string.Compare(left, right, StringComparison.Ordinal);
        });
        OperatorBindingSource.Clear();
        foreach (FormOperationController val in auxList)
        {
            OperatorBindingSource.Add(val);
        }
    }


    // This might not work on unix, but it also might. I also don't know how proton handles these, it would likely work.
    [SupportedOSPlatform("windows")]
    static void OpenFileWithDefaultApp(string path)
    {
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void DgvFilesCellContentClick(object sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            switch (e.ColumnIndex)
            {
                case 0:
                    AddTraceMessage("UI: Sorting logs");
                    _fileNameSorting *= -1;
                    SortDgvFiles();
                    LocationDataGridViewTextBoxColumn.HeaderText = "Input File " + (_fileNameSorting < 0 ? "↓" : "↑");
                    break;
                default:
                    break;
            }
            return;
        }
        var operation = (FormOperationController)OperatorBindingSource[e.RowIndex];
        switch (e.ColumnIndex)
        {
            case 2:
                if (operation.State == OperationState.Complete && e.Button == MouseButtons.Right && operation.DPSReportLink != null)
                {
                    Clipboard.SetText(operation.DPSReportLink);
                    MessageBox.Show("UI: dps.report link copied to clipbloard");
                }
                else if (e.Button == MouseButtons.Left)
                {
                    switch (operation.State)
                    {
                        case OperationState.Ready:
                        case OperationState.UnComplete:
                            AddTraceMessage("UI: Run single log parsing");
                            QueueOrRunOperation(operation);
                            BtnCancelAll.Enabled = true;
                            break;

                        case OperationState.Parsing:
                        case OperationState.Queued:
                            AddTraceMessage("UI: Cancel single log parsing");
                            operation.ToCancelState();
                            break;

                        case OperationState.Pending:
                            var operations = new HashSet<FormOperationController>(_logQueue);
                            _logQueue.Clear();
                            operations.Remove(operation);
                            foreach (FormOperationController op in operations)
                            {
                                _logQueue.Enqueue(op);
                            }
                            operation.ToReadyState();
                            break;

                        case OperationState.Complete:
                            AddTraceMessage("UI: Opening generated files");
                            foreach (string path in operation.OpenableFiles)
                            {
                                if (File.Exists(path))
                                {
                                    OpenFileWithDefaultApp(path);
                                }
                            }
                            if (operation.OpenableFiles.Count < operation.GeneratedFiles.Count && operation.OutLocation != null && Directory.Exists(operation.OutLocation))
                            {
                                OpenFileWithDefaultApp(operation.OutLocation);
                            }
                            break;
                    }
                }
                else if (e.Button == MouseButtons.Middle)
                {
                    switch (operation.State)
                    {

                        case OperationState.Complete:
                            AddTraceMessage("UI: Opening folder where outputs have been generated");
                            if (operation.OutLocation != null && Directory.Exists(operation.OutLocation))
                            {
                                OpenFileWithDefaultApp(operation.OutLocation);
                            }
                            break;
                    }
                }
                break;
            case 3:
                if (e.Button == MouseButtons.Left)
                {
                    switch (operation.State)
                    {
                        case OperationState.Complete:
                            AddTraceMessage("UI: Reparse log");
                            QueueOrRunOperation(operation);
                            BtnCancelAll.Enabled = true;
                            break;
                        default:
                            break;
                    }
                }
                break;
            default:
                break;
        }
    }

    private void DgvFilesCellContentDoubleClick(object sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            return;
        }
        var operation = (FormOperationController)OperatorBindingSource[e.RowIndex];
        switch (e.ColumnIndex)
        {
            case 0:
                if (e.Button == MouseButtons.Left)
                {
                    if (operation.EvtcFile.FileInfo.Exists)
                    {
                        OpenFileWithDefaultApp(operation.EvtcFile.FileInfo.DirectoryName);
                    }
                }
                break;
            default:
                break;
        }
    }

    private void BtnPopulateFromDirectory(object sender, EventArgs e)
    {
        string path = null;
        AddTraceMessage("UI: Populating from directory");
        using (var fbd = new FolderBrowserDialog())
        {
            if (Directory.Exists(Settings.Default.AutoAddPath))
            {
                fbd.SelectedPath = Settings.Default.AutoAddPath;
            }
            fbd.ShowNewFolderButton = false;
            DialogResult result = fbd.ShowDialog();

            if (result == DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
            {
                path = fbd.SelectedPath;
            }
        }
        DateTime currentTime = DateTime.Now;
        if (path != null)
        {
            AddTraceMessage("UI: Adding files from " + path);
            var toAdd = ProgramHelper.FetchSupportedFormatsFrom(path, Settings.Default.PopulateHourLimit, currentTime);
            AddLogFiles(toAdd);
        }
    }

    #endregion FILES UI

    #region FILE WATCHER
    private void UpdateWatchDirectoryWatcher(object sender, EventArgs e)
    {
        UpdateWatchDirectory();
    }
    /// <summary>
    /// Waits 3 seconds, checks if the file still exists and then adds it to the queue.
    /// This is neccessary because:
    /// 1.) Arc needs some time to complete writing the log file. The watcher gets triggered as soon as the writing starts.
    /// 2.) When Arc is configured to use ZIP compression, the log file is still created as usual, but after the file is written
    ///     it is then zipped and deleted again. Therefore the watcher gets triggered twice, first for the .evtc and then for the .zip.
    /// 3.) Zipping the file also needs time, so we have to wait a bit there too.
    /// </summary>
    /// <param name="path"></param>
    private async void AddDelayed(string path)
    {
        await Task.Delay(3000).ConfigureAwait(false);
        if (File.Exists(path))
        {
            AddTraceMessage("File Watcher: adding " + path);
            if (DgvFiles.InvokeRequired)
            {
                DgvFiles.Invoke(new Action(() => AddLogFiles(new string[] { path })));
            }
            else
            {
                AddLogFiles(new string[] { path });
            }
        }
    }

    private void LogFileWatcher_Created(object sender, FileSystemEventArgs e)
    {
        if (ProgramHelper.IsSupportedFormat(e.FullPath))
        {
            AddTraceMessage("File Watcher: created " + e.FullPath);
            AddDelayed(e.FullPath);
        }
    }

    private void LogFileWatcher_Renamed(object sender, RenamedEventArgs e)
    {
        if (ProgramHelper.IsTemporaryCompressedFormat(e.OldFullPath) && ProgramHelper.IsCompressedFormat(e.FullPath))
        {
            AddTraceMessage("File Watcher: renamed " + e.OldFullPath + " to " + e.FullPath);
            AddDelayed(e.FullPath);
        }
        else if (ProgramHelper.IsTemporaryFormat(e.OldFullPath) && ProgramHelper.IsSupportedFormat(e.FullPath))
        {
            AddTraceMessage("File Watcher: renamed " + e.OldFullPath + " to " + e.FullPath);
            AddDelayed(e.FullPath);
        }
    }
    private void UpdateWatchDirectory()
    {
        if (Settings.Default.AutoAdd && Directory.Exists(Settings.Default.AutoAddPath))
        {
            LogFileWatcher.Path = Settings.Default.AutoAddPath;
            LblWatchingDir.Text = "Watching for log files in " + Settings.Default.AutoAddPath;
            LogFileWatcher.EnableRaisingEvents = true;
            LblWatchingDir.Visible = true;
            AddTraceMessage("Settings: Updated watch directory to " + Settings.Default.AutoAddPath);
        }
        else
        {
            Settings.Default.AutoAdd = false;
            LblWatchingDir.Visible = false;
            LogFileWatcher.EnableRaisingEvents = false;
        }
    }
    #endregion FILE WATCHER
    #region DISCORD
    private string DiscordBatch(out List<ulong> ids)
    {
        ids = [];
        var operations = new List<FormOperationController>(OperatorBindingSource.Count);
        foreach (FormOperationController operation in OperatorBindingSource)
        {
            operations.Add(operation);
        }
        return _programHelper.HandleBatchedDiscordEmbed(ids, operations, AddTraceMessage);
    }

    private void AutoUpdateDiscordBatch()
    {
        if (!Settings.Default.AutoDiscordBatch)
        {
            return;
        }
        AddTraceMessage("Discord: Auto update Discord Batch");
        ChkAutoDiscordBatch.Enabled = false;
        foreach (ulong id in _currentDiscordMessageIDs)
        {
            AddTraceMessage("Discord: deleting existing message " + id);
            try
            {
                WebhookController.DeleteMessage(_programHelper.Settings.WebhookURL, id, out string message);
                AddTraceMessage("Discord: deleted existing message " + message);
            }
            catch (Exception ex)
            {
                AddTraceMessage("Discord: couldn't deleted existing message " + ex.Message);
            }
        }
        _currentDiscordMessageIDs.Clear();
        DiscordBatch(out _currentDiscordMessageIDs);
        ChkAutoDiscordBatch.Enabled = true;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnDiscordBatchClick(object sender, EventArgs e)
    {
        BtnDiscordBatch.Enabled = false;
        ChkAutoDiscordBatch.Enabled = false;
        BtnParse.Enabled = false;
        AddTraceMessage("UI: Manual Discord Batch");
        MessageBox.Show(DiscordBatch(out _));
        //    
        BtnDiscordBatch.Enabled = !_anyRunning;
        ChkAutoDiscordBatch.Enabled = !_anyRunning;
        BtnParse.Enabled = !_anyRunning;
    }
    #endregion DISCORD
    #region TRACES
    private void _AddTraceMessage(string message)
    {
        if (!Settings.Default.ApplicationTraces)
        {
            return;
        }
        if (!Directory.Exists(ProgramHelper.EILogPath))
        {
            Directory.CreateDirectory(ProgramHelper.EILogPath);
        }
        if (!File.Exists(_traceFileName))
        {
            using StreamWriter sw = File.CreateText(_traceFileName);
            sw.WriteLine(message);
        }
        else
        {
            using StreamWriter sw = File.AppendText(_traceFileName);
            sw.WriteLine(message);
        }
    }

    private void AddTraceMessage(string message)
    {
        if (DgvFiles.InvokeRequired)
        {
            DgvFiles.Invoke(new Action(() => _AddTraceMessage(message)));
        }
        else
        {
            _AddTraceMessage(message);
        }
    }

    private void UpdateTracesWatcher(object sender, EventArgs e)
    {
        if (sender is List<string> traces)
        {
            traces.ForEach(x => AddTraceMessage("Updater: " + x));
        }
    }
    #endregion TRACES
    #region SETTINGS
    // UI 
    private void ChkApplicationTracesCheckedChanged(object sender, EventArgs e)
    {
        Settings.Default.ApplicationTraces = ChkApplicationTraces.Checked;
        AddTraceMessage("Settings: " + (Settings.Default.ApplicationTraces ? "Enabled traces" : "Disabled traces"));
    }

    private void NumericCustomPopulateLimitValueChanged(object sender, EventArgs e)
    {
        Settings.Default.PopulateHourLimit = (long)NumericCustomPopulateLimit.Value;
        AddTraceMessage("Settings: Updated populate function hour limit to " + Settings.Default.PopulateHourLimit);
    }
    private void ChkAutoDiscordBatchCheckedChanged(object sender, EventArgs e)
    {
        Settings.Default.AutoDiscordBatch = ChkAutoDiscordBatch.Checked;
        AddTraceMessage("Settings: " + (Settings.Default.AutoDiscordBatch ? "Enabled automatic discord batching" : "Disabled automatic discord batching"));
    }

    private void EnableSettingsWatcher(object sender, EventArgs e)
    {
        AddTraceMessage("Settings: Closing settings");
        BtnSettings.Enabled = true;
    }

    /// <summary>
    /// Invoked when the 'Settings' button is clicked. Opens the settings window
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnSettingsClick(object sender, EventArgs e)
    {
        AddTraceMessage("Settings: Opening settings");
        _settingsForm.Show();
        BtnSettings.Enabled = false;
    }

    private void LoadSettingsWatcher(object sender, EventArgs e)
    {
        AddTraceMessage("Settings: Loaded settings");
        ChkApplicationTraces.Checked = Settings.Default.ApplicationTraces;
        ChkAutoDiscordBatch.Checked = Settings.Default.AutoDiscordBatch;
        NumericCustomPopulateLimit.Value = Settings.Default.PopulateHourLimit;
    }
    #endregion SETTINGS

    #region AUTO UPDATE

    private void BtnCheckUpdates_Click(object sender, EventArgs e)
    {
        AddTraceMessage("Updater: Checking for updates");

        Task.Factory.StartNew(async () =>
        {
            var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Settings.Default.UpdateLastChecked = time;
            List<string> traces = [];
            Updater.UpdateInfo? info = await Updater.CheckForUpdate(AssetName, traces);
            traces.ForEach(x => AddTraceMessage("Updater: " + x));
#if DEBUG
            var force = true;
#else
            var force = false;
#endif
            if (info != null)
            {
                if (info.Value.UpdateAvailable || force)
                {
                    AddTraceMessage("Updater: Update found, opening UI");
#pragma warning disable CA1849 // Call async methods when in an async method
                    Invoke(() => // Must run on UI thread
                    {
                        Settings.Default.UpdateAvailable = info.Value.UpdateAvailable;
                        VersionLabelUpdate(Application.ProductVersion, info.Value.UpdateAvailable);
                        var updaterForm = new UpdaterForm(info.Value);
                        updaterForm.UpdateStartedEvent += UpdateStartedWatcher;
                        updaterForm.UpdateTracesEvent += UpdateTracesWatcher;
                        updaterForm.ShowDialog(this);
                    });
#pragma warning restore CA1849 // Call async methods when in an async method
                }
                else
                {
                    AddTraceMessage("Updater: Up to date");
                    Settings.Default.UpdateAvailable = false;
                    VersionLabelUpdate(Application.ProductVersion, false);
                    MessageBox.Show(this, "Elite Insights is up to date.", "GW2 Elite Insights Parser", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            else
            {
                MessageBox.Show(this, "Update tentative failed, plase try again later or update manually.", "GW2 Elite Insights Parser", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private void VersionLabelUpdate(string version, bool isAvailable)
    {
        LblVersion.Text = isAvailable ? version + " (Update Available)" : version;
    }

    private void UpdateStartedWatcher(object sender, EventArgs e)
    {
        if (sender is UpdaterForm updaterForm)
        {
            AddTraceMessage("Updater: Update started");
            updaterForm.Close();
            Close();
        }
    }
    #endregion AUTO UPDATE
}
