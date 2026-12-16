using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace GW2EIParserAvalonia.Navigation;

internal sealed class TableViewCellNavigation : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsEnabledProperty = AvaloniaProperty.RegisterAttached<TableViewCellNavigation, TableView, bool>("IsEnabled");

    private sealed class NavigationState
    {
        public int ActiveRowIndex { get; set; } = -1;
        public int ActiveColumnIndex { get; set; } = -1;
        public bool FocusCellAfterPointerRelease { get; set; }
    }

    private static readonly ConditionalWeakTable<TableView, NavigationState> States = new();

    static TableViewCellNavigation()
    {
        IsEnabledProperty.Changed.AddClassHandler<TableView>(OnIsEnabledChanged);
    }

    public static bool GetIsEnabled(TableView table)
    {
        return table.GetValue(IsEnabledProperty);
    }

    public static void SetIsEnabled(TableView table, bool value)
    {
        table.SetValue(IsEnabledProperty, value);
    }

    private static NavigationState GetState(TableView table)
    {
        return States.GetValue(table, _ => new NavigationState());
    }

    private static void OnIsEnabledChanged(TableView table, AvaloniaPropertyChangedEventArgs e)
    {
        table.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
        table.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
        table.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);

        if (!GetIsEnabled(table))
        {
            return;
        }

        table.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        table.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        table.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public static TableViewCell? GetFocusedCell(TableView table)
    {
        var focusedCell = FindAncestor<TableViewCell>(GetFocusedVisual(table));

        if (focusedCell is not null)
        {
            return focusedCell;
        }

        var columns = GetVisibleColumns(table);

        if (columns.Length == 0)
        {
            return null;
        }

        var state = GetState(table);
        var rowIndex = table.SelectedIndex >= 0 ? table.SelectedIndex : state.ActiveRowIndex;

        if (rowIndex < 0 || rowIndex >= table.Items.Count)
        {
            return null;
        }

        // Clamping because of column visibility, for example enabling/disabling the traces column.
        var columnIndex = Math.Clamp(state.ActiveColumnIndex, 0, columns.Length - 1);
        return GetCellAt(table, rowIndex, columns[columnIndex]);
    }

    private static Visual? GetFocusedVisual(TableView table)
    {
        return TopLevel.GetTopLevel(table)?.FocusManager?.GetFocusedElement() as Visual;
    }

    private static T? FindAncestor<T>(Visual? visual) where T : Visual
    {
        for (var current = visual; current is not null; current = current.GetVisualParent())
        {
            if (current is T match)
            {
                return match;
            }
        }

        return null;
    }

    private static TableViewColumn[] GetVisibleColumns(TableView table)
    {
        return table.Columns.Where(column => column.IsVisible).ToArray();
    }

    private static int GetRowIndex(TableView table, TableViewRow row)
    {
        var index = table.IndexFromContainer(row);
        return index >= 0 ? index : table.Items.IndexOf(row.DataContext);
    }

    private static TableViewCellsPresenter? GetCellsPresenter(TableViewRow row)
    {
        return row.GetVisualDescendants().OfType<TableViewCellsPresenter>().FirstOrDefault();
    }

    private static TableViewCell? FindCellAtPointer(TableViewRow row, PointerEventArgs e)
    {
        var presenter = GetCellsPresenter(row);

        if (presenter is null)
        {
            return null;
        }

        var position = e.GetPosition(presenter);

        return presenter.Children.OfType<TableViewCell>().FirstOrDefault(cell => cell.IsVisible && cell.Bounds.Contains(position));
    }

    private static void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not TableView table)
        {
            return;
        }

        var state = GetState(table);
        state.FocusCellAfterPointerRelease = false;

        if (!e.GetCurrentPoint(table).Properties.IsLeftButtonPressed || e.Source is not Visual source)
        {
            return;
        }

        var row = FindAncestor<TableViewRow>(source);

        if (row is null)
        {
            return;
        }

        var rowIndex = GetRowIndex(table, row);

        if (rowIndex < 0 || rowIndex >= table.Items.Count)
        {
            return;
        }

        if (table.SelectionMode == SelectionMode.Single)
        {
            table.SelectedItem = row.DataContext;
        }

        state.ActiveRowIndex = rowIndex;

        var cell = FindAncestor<TableViewCell>(source) ?? FindCellAtPointer(row, e);

        if (cell?.Column is null)
        {
            return;
        }

        var columns = GetVisibleColumns(table);
        var columnIndex = columns.IndexOf(cell.Column);

        if (columnIndex < 0)
        {
            return;
        }

        state.ActiveColumnIndex = columnIndex;
        state.FocusCellAfterPointerRelease = !ShouldPreserveChildFocus(source, cell);
    }

    private static bool ShouldPreserveChildFocus(Visual? source, TableViewCell cell)
    {
        for (var current = source; current is not null && !ReferenceEquals(current, cell); current = current.GetVisualParent())
        {
            if (current is not Button && current is InputElement { Focusable: true })
            {
                return true;
            }
        }

        return false;
    }

    private static void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is not TableView table || e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        var state = GetState(table);

        if (!state.FocusCellAfterPointerRelease)
        {
            return;
        }

        state.FocusCellAfterPointerRelease = false;

        var rowIndex = state.ActiveRowIndex;
        var columnIndex = state.ActiveColumnIndex;
        var columns = GetVisibleColumns(table);

        if (rowIndex < 0 || rowIndex >= table.Items.Count || columnIndex < 0 || columnIndex >= columns.Length)
        {
            return;
        }

        var item = table.Items[rowIndex];
        var column = columns[columnIndex];

        Dispatcher.UIThread.Post(() =>
        {
            if (!table.IsVisible || table.Items.Count == 0)
            {
                return;
            }

            var currentRowIndex = table.Items.IndexOf(item);

            if (currentRowIndex < 0)
            {
                currentRowIndex = Math.Min(rowIndex, table.Items.Count - 1);
            }

            var currentItem = table.Items[currentRowIndex];

            if (table.SelectionMode == SelectionMode.Single)
            {
                table.SelectedItem = currentItem;
            }

            state.ActiveRowIndex = currentRowIndex;
            state.ActiveColumnIndex = columnIndex;

            table.UpdateLayout();

            var cell = GetCellAt(table, currentRowIndex, column);

            if (cell is null)
            {
                return;
            }

            var focusManager = TopLevel.GetTopLevel(table)?.FocusManager;

            if (focusManager is null)
            {
                return;
            }

            focusManager.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
            focusManager.Focus(cell, NavigationMethod.Tab, KeyModifiers.None);

        }, DispatcherPriority.Background);
    }

    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TableView table || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))
        {
            return;
        }

        var columns = GetVisibleColumns(table);

        if (columns.Length == 0)
        {
            return;
        }

        var state = GetState(table);
        var focusedVisual = GetFocusedVisual(table);

        var focusedCell = FindAncestor<TableViewCell>(focusedVisual);
        var focusedRow = FindAncestor<TableViewRow>(focusedVisual);

        var columnIndex = focusedCell is not null ? columns.IndexOf(focusedCell.Column) : state.ActiveColumnIndex;
        var rowIndex = focusedRow is not null ? GetRowIndex(table, focusedRow) : state.ActiveRowIndex >= 0 ? state.ActiveRowIndex : table.SelectedIndex;

        if (rowIndex < 0 || rowIndex >= table.Items.Count || columnIndex < 0 || columnIndex >= columns.Length)
        {
            return;
        }

        e.Handled = true;

        switch (e.Key)
        {
            case Key.Left:
                columnIndex--;
                break;
            case Key.Right:
                columnIndex++;
                break;
            case Key.Up:
                rowIndex--;
                break;
            case Key.Down:
                rowIndex++;
                break;
        }

        if (rowIndex < 0 || rowIndex >= table.Items.Count || columnIndex < 0 || columnIndex >= columns.Length)
        {
            return;
        }

        FocusCellAt(table, rowIndex, columnIndex, columns[columnIndex]);
    }

    private static void FocusCellAt(TableView table, int rowIndex, int columnIndex, TableViewColumn column)
    {
        if (rowIndex < 0 || rowIndex >= table.Items.Count || columnIndex < 0 || !column.IsVisible)
        {
            return;
        }

        var state = GetState(table);

        state.ActiveRowIndex = rowIndex;
        state.ActiveColumnIndex = columnIndex;

        var item = table.Items[rowIndex];

        if (table.SelectionMode == SelectionMode.Single)
        {
            table.SelectedItem = item;
        }

        table.ScrollIntoView(item!);
        table.UpdateLayout();

        if (TryFocusCell(table, rowIndex, column))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            table.UpdateLayout();
            TryFocusCell(table, rowIndex, column);
        }, DispatcherPriority.Input);
    }

    private static TableViewCell? GetCellAt(TableView table, int rowIndex, TableViewColumn column)
    {
        if (rowIndex < 0 || rowIndex >= table.Items.Count || table.ContainerFromIndex(rowIndex) is not TableViewRow row)
        {
            return null;
        }

        return GetCellsPresenter(row)?.Children.OfType<TableViewCell>().FirstOrDefault(cell => cell.IsVisible && ReferenceEquals(cell.Column, column));
    }

    private static bool TryFocusCell(TableView table, int rowIndex, TableViewColumn column)
    {
        var cell = GetCellAt(table, rowIndex, column);
        return cell?.Focus(NavigationMethod.Directional, KeyModifiers.None) ?? false;
    }

    public static void FocusCellAfterRemoval(TableView table, int removedRowIndex, TableViewColumn column)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!table.IsVisible || table.Items.Count == 0)
            {
                return;
            }

            var columns = GetVisibleColumns(table);
            var columnIndex = columns.IndexOf(column);

            if (columnIndex < 0)
            {
                return;
            }

            var rowIndex = Math.Min(removedRowIndex, table.Items.Count - 1);

            FocusCellAt(table, rowIndex, columnIndex, columns[columnIndex]);

        }, DispatcherPriority.Background);
    }
}
