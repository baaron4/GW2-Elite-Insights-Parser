using System;
using System.Threading.Tasks;
using Avalonia.Input;
using GW2EIParserAvalonia.Services;
using GW2EIParserAvalonia.ViewModels;

namespace GW2EIParserAvalonia.Navigation;

internal static class KeyboardShortcuts
{
    public static async Task<bool> HandleMainWindowKeyDownAsync(KeyEventArgs e, MainWindowViewModel viewModel, IApplicationTrace trace,
        Func<Task> filePicker,
        Func<Task> populateFromDirectory,
        Func<Task> checkUpdates,
        Func<Task> sendAllToDiscord,
        Func<Task> openSettings)
    {
        switch (e.Key)
        {
            // CTRL + SHIFT + S = Open settings
            case Key.S when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                trace.Add("UI: Open settings (shortcut)");
                await openSettings();
                return true;
            // CTRL + SHIFT + F = Open file picker
            case Key.F when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                trace.Add("UI: Open file picker (shortcut)");
                await filePicker();
                return true;
            // CTRL + SHIFT + U = Check for EI updates
            case Key.U when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                if (!viewModel.CheckUpdatesEnabled)
                {
                    return false;
                }
                trace.Add("UI: Check for EI updates (shortcut)");
                await checkUpdates();
                return true;
            // CTRL + SHIFT + DELETE = Clear all logs
            case Key.Delete when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                viewModel.ClearAll();
                trace.Add("UI: Clear all logs (shortcut)");
                return true;
            // CTRL + Z = Undo clear
            case Key.Z when e.KeyModifiers == (KeyModifiers.Control):
                viewModel.UndoDelete();
                trace.Add("UI: Undo deleted logs (shortcut)");
                return true;
            // CTRL + SHIFT + O = Populate from directory
            case Key.O when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                trace.Add("UI: Populate from directory (shortcut)");
                await populateFromDirectory();
                return true;
            // CTRL + SHIFT + P = Parse all files
            case Key.P when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                if (!viewModel.ParseEnabled)
                {
                    return false;
                }

                trace.Add("UI: Parse all files (shortcut)");
                viewModel.ParseAll();
                return true;
            // CTRL + SHIFT + K = Cancel all parsing operations
            case Key.K when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                if (!viewModel.CancelAllEnabled)
                {
                    return false;
                }

                trace.Add("UI: Cancel all parsing operations (shortcut)");
                viewModel.CancelAll();
                return true;
            // CTRL + SHIFT + D = Send all to Discord
            case Key.D when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                if (!viewModel.DiscordBatchEnabled)
                {
                    return false;
                }

                trace.Add("UI: Send all to Discord (shortcut)");
                await sendAllToDiscord();
                return true;
            // CTRL + SHIFT + END = Clear uncompleted logs
            case Key.End when e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift):
                viewModel.ClearUncompleted();
                trace.Add("UI: Clear uncompleted logs (shortcut)");
                return true;
            default:
                return false;
        }
    }

    public static bool HandleLogGridKeyDown(KeyEventArgs e, MainWindowViewModel viewModel, IApplicationTrace trace,
        Func<bool> activateCurrentCellCommand)
    {
        if (viewModel.SelectedLogFile is not LogFileViewModel logFile)
        {
            return false;
        }

        switch (e.Key)
        {
            // CTRL + P = Parse / Re-Parse
            case Key.P when e.KeyModifiers == KeyModifiers.Control:
                if (logFile.ReParseEnabled)
                {
                    trace.Add("UI: Re-Parse requested for log " + logFile.InputFilePath + " (shortcut)");
                    logFile.ReParseCommand.Execute(null);
                    return true;
                }
                trace.Add("UI: Parse/re-parse selected log " + logFile.InputFilePath + " (shortcut)");
                logFile.Action();
                return true;
            // CTRL + O = Open
            case Key.O when e.KeyModifiers == KeyModifiers.Control:
                logFile.Action();
                trace.Add("UI: Open selected log " + logFile.InputFilePath + " (shortcut)");
                return true;
            // CTRL + K = Cancel
            case Key.K when e.KeyModifiers == KeyModifiers.Control:
                logFile.Action();
                trace.Add("UI: Executed action on selected log " + logFile.InputFilePath + " (shortcut)");
                return true;
            // CTRL + T = Open traces
            case Key.T when e.KeyModifiers == KeyModifiers.Control:
                logFile.OpenTracesCommand();
                trace.Add("UI: Open traces for selected log " + logFile.InputFilePath + " (shortcut)");
                return true;
            // CTRL + I = Inspect
            case Key.I when e.KeyModifiers == KeyModifiers.Control:
                logFile.InspectLogCommand();
                trace.Add("UI: Inspect selected log " + logFile.InputFilePath + " (shortcut)");
                return true;
            // CTRL + Delete = Remove selected log
            case Key.Delete when e.KeyModifiers == KeyModifiers.Control:
                viewModel.RemoveSelectedLog();
                trace.Add("UI: Removed selected log row (shortcut)");
                return true;
            // Enter = Activate current button
            case Key.Enter when e.KeyModifiers == KeyModifiers.None:
                if (!activateCurrentCellCommand())
                {
                    return false;
                }
                trace.Add("UI: Activated button in selected log cell (shortcut)");
                return true;
            // Escape = Unfocus selected log
            case Key.Escape when e.KeyModifiers == KeyModifiers.None:
                viewModel.UnfocusSelectedLog();
                trace.Add("UI: Unfocused selected log row (shortcut)");
                return true;
            default:
                return false;
        }
    }


    public static async Task<bool> HandleSettingsWindowKeyDown(KeyEventArgs e, SettingsViewModel viewModel, IApplicationTrace trace,
        Func<Task> loadSettings,
        Func<Task> saveSettings)
    {
        switch (e.Key)
        {
            // CTRL + S = Save Settings
            case Key.S when e.KeyModifiers == KeyModifiers.Control:
                trace.Add("UI: Save settings (shortcut)");
                await saveSettings();
                return true;
            // CTRL + L = Load Settings
            case Key.L when e.KeyModifiers == KeyModifiers.Control:
                trace.Add("UI: Load settings (shortcut)");
                await loadSettings();
                return true;
            default:
                return false;
        }
    }
}
