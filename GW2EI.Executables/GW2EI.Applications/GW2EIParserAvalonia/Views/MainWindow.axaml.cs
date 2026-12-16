using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GW2EIEvtcParser.ParserHelpers;
using GW2EIParserAvalonia.Navigation;
using GW2EIParserAvalonia.Services;
using GW2EIParserAvalonia.ViewModels;
using GW2EIParserCommons.Properties;
using GW2EIUpdater;

namespace GW2EIParserAvalonia.Views;

internal sealed partial class MainWindow : Window, IDisposable
{
    private FileSystemWatcher? _logFileWatcher;
    private readonly IApplicationTrace _trace = null!;

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, MainWindow_KeyDown, RoutingStrategies.Bubble, handledEventsToo: true);
        Closing += (sender, e) => Settings.Default.Save();
    }

    public MainWindow(IApplicationTrace trace) : this()
    {
        _trace = trace;

        UpdateFileWatcher();
    }


    private async void MainWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        // Arrow keys have already been handled by TableView.
        if (e.Handled &&
            (e.Key is Key.Left or Key.Right or Key.Up or Key.Down))
        {
            return;
        }

        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (LogFilesGrid.IsKeyboardFocusWithin && KeyboardShortcuts.HandleLogGridKeyDown(e, viewModel, _trace, ActivateCurrentCellCommand))
        {
            e.Handled = true;
            return;
        }

        e.Handled = await KeyboardShortcuts.HandleMainWindowKeyDownAsync(e, viewModel, _trace, FilePickerAsync, PopulateFromDirectoryAsync, CheckUpdatesAsync, SendAllToDiscordAsync, OpenSettingsWindow);
    }


    private bool ActivateCurrentCellCommand()
    {
        var cell = TableViewCellNavigation.GetFocusedCell(LogFilesGrid);
        if (LogFilesGrid.SelectedItem is not LogFileViewModel log || cell?.Column is not TableViewColumn column)
        {
            return false;
        }

        switch (column.Name)
        {
            case "RemoveAction":
                var removedRowIndex = LogFilesGrid.Items.IndexOf(log);
                log.RemoveCommand.Execute(null);

                if (removedRowIndex >= 0)
                {
                    TableViewCellNavigation.FocusCellAfterRemoval(LogFilesGrid, removedRowIndex, column);
                }

                return true;
            case "ParseCancelAction":
                log.ActionCommand.Execute(null);
                return true;
            case "ReParseAction":
                log.ReParseCommand.Execute(null);
                return true;
            case "TracesAction":
                log.OpenTracesCommand();
                return true;
            case "InspectAction":
                log.InspectLogCommand();
                return true;
            default:
                return false;
        }
    }

    private async void AddFilesButton_Click(object? sender, RoutedEventArgs e)
    {
        await FilePickerAsync();
    }

    private async void SettingsButton_Click(object? sender, RoutedEventArgs e)
    {
        await OpenSettingsWindow();
    }

    private async Task OpenSettingsWindow()
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }
        viewModel.SettingsEnabled = false;
        var window = new SettingsWindow(viewModel.SettingsViewModel, _trace);
        window.Show();
        window.Closed += (sender, e) =>
        {
            UpdateFileWatcher();
            viewModel.SettingsEnabled = true;
        };
    }

    private async void PopulateButton_Click(object? sender, RoutedEventArgs e)
    {
        await PopulateFromDirectoryAsync();
    }

    private async Task PopulateFromDirectoryAsync()
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
                Title = "Select log directory",
                AllowMultiple = false
            });

        var folder = folders.FirstOrDefault();

        if (folder is null)
        {
            return;
        }

        var path = folder.TryGetLocalPath();

        if (!string.IsNullOrWhiteSpace(path))
        {
            viewModel.AddFilesFromDirectory(path);
        }
    }

    private void ParseAllButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.ParseAll();
        _trace.Add("UI: Parse all files");
    }

    private void CancelAllButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.CancelAll();
        _trace.Add("UI: Cancelling all pending and ongoing parsing operations");
    }

    private void ClearAllButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.ClearAll();
        _trace.Add("UI: Clearing all logs");
    }

    private void ClearUncompletedButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.ClearUncompleted();
        _trace.Add("UI: Clearing uncompleted logs (failed to parse)");
    }

    private void UpdateFileWatcher()
    {
        _logFileWatcher?.Dispose();

        if (!Settings.Default.AutoAdd || !Directory.Exists(Settings.Default.AutoAddPath))
        {
            return;
        }

        _logFileWatcher = new FileSystemWatcher(Settings.Default.AutoAddPath)
        {
            IncludeSubdirectories = true,
            EnableRaisingEvents = true
        };

        _logFileWatcher.Created += LogFileWatcher_Created;
        _logFileWatcher.Renamed += LogFileWatcher_Renamed;
    }

    private void LogFileWatcher_Created(object sender, FileSystemEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.HandleCreatedFile(e.FullPath);
            }
        });
    }

    private void LogFileWatcher_Renamed(object sender, RenamedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.HandleRenamedFile(e.OldFullPath, e.FullPath);
            }
        });
    }

    private void MainWindow_DragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Formats.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
        }
    }

    private void MainWindow_Drop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var files = e.DataTransfer.TryGetFiles();

        if (files is null)
        {
            return;
        }

        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();

            if (path is not null)
            {
                viewModel.AddFile(path);
            }
        }
    }

    private async void LogFilesGrid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        var row = (e.Source as Visual)?.FindAncestorOfType<TableViewRow>();
        var header = (e.Source as Visual)?.FindAncestorOfType<TableViewColumnHeader>();
        if (header != null || row != null)
        {
            return;
        }

        await FilePickerAsync();
    }

    public async Task FilePickerAsync()
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Select GW2 EVTC Combat Logs",
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType("GW2 EVTC Combat Logs")
                    {
                        Patterns = SupportedFileFormats.SupportedFormats.Select(format => $"*{format}").ToList()
                    }
                ]
            });

        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();
            if (path != null)
            {
                viewModel.AddFile(path);
            }
        }
    }

    private async void CheckUpdatesButton_Click(object? sender, RoutedEventArgs e)
    {
        await CheckUpdatesAsync();
    }

    private async Task CheckUpdatesAsync()
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        _trace.Add("Updater: Checking for updates");

        var traces = new List<string>();
        Updater.UpdateInfo? info = await Updater.CheckForUpdate(MainWindowViewModel.AssetName, traces);
        traces.ForEach(x => _trace.Add("Updater: " + x));
#if DEBUG
        var force = true;
#else
        var force = false;
#endif
        if (info is null)
        {
            _trace.Add("Updater: UpdateInfo is null");
            var messageWindow = new MessageWindow("Update tentative failed, plase try again later or update manually.", _trace);
            await messageWindow.ShowDialog(this);
            return;
        }

        if (info.Value.UpdateAvailable || force)
        {
            _trace.Add("Updater: Update found, opening UI");
            Settings.Default.UpdateAvailable = info.Value.UpdateAvailable;
            viewModel.UpdateVersionLabel(info.Value.UpdateAvailable);

            var updaterWindow = new UpdaterWindow(info.Value, _trace);
            updaterWindow.UpdateStarted += (_, _) =>
            {
                updaterWindow.Close();
            };

            await updaterWindow.ShowDialog(this);
        }
        else
        {
            _trace.Add("Updater: Up to date");
            Settings.Default.UpdateAvailable = false;
            viewModel.UpdateVersionLabel(false);

            var messageWindow = new MessageWindow("Elite Insights is up to date.", _trace);

            await messageWindow.ShowDialog(this);
        }
    }

    private async void SendAllToDiscordButton_Click(object? sender, RoutedEventArgs e)
    {
        await SendAllToDiscordAsync();
    }

    private async Task SendAllToDiscordAsync()
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var message = await viewModel.SendAllToDiscordAsync();
        var messageWindow = new MessageWindow(message, _trace);
        await messageWindow.ShowDialog(this);
    }

    public void Dispose()
    {
        _logFileWatcher?.Dispose();
    }
}
