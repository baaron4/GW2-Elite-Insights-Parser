using System;
using System.Threading.Tasks;
using Avalonia.Input;
using GW2EIParserAvalonia.Services;
using GW2EIParserAvalonia.ViewModels;

namespace GW2EIParserAvalonia;

internal static class KeyboardShortcuts
{
    public static async Task<bool> HandleMainWindowKeyDownAsync(KeyEventArgs e, MainWindowViewModel viewModel, IApplicationTrace trace,
        Func<Task> filePicker,
        Func<Task> populateFromDirectory,
        Func<Task> checkUpdates,
        Func<Task> sendAllToDiscord)
    {
        switch (e.Key)
        {
            // CTRL + O = Open file picker
            case Key.O when e.KeyModifiers == KeyModifiers.Control:
                trace.Add("UI: Open file picker (shortcut)");
                await filePicker();
                return true;

            // CTRL + U = Check for EI updates
            case Key.U when e.KeyModifiers == KeyModifiers.Control:
                if (!viewModel.CheckUpdatesEnabled)
                {
                    return false;
                }

                trace.Add("UI: Check for EI updates (shortcut)");
                await checkUpdates();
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

            // Enter = Activate current button
            case Key.Enter when e.KeyModifiers == KeyModifiers.None:
                if (!activateCurrentCellCommand())
                {
                    return false;
                }

                trace.Add("UI: Activated button in selected log cell (Enter)");
                return true;

            default:
                return false;
        }
    }
}
