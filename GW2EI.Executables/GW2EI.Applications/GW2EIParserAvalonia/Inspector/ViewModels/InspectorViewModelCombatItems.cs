using System;
using CommunityToolkit.Mvvm.ComponentModel;
using GW2EIParserAvalonia.Collections;
using GW2EIParserAvalonia.Models;

namespace GW2EIParserAvalonia.ViewModels;

internal partial class InspectorViewModel : ObservableObject
{
    public FilteredCollectionView CombatItemsView { get; }
    public int CombatItemCount => CombatItemsView.Count;

    [ObservableProperty]
    public partial string? StateChangeFilter { get; set; }

    partial void OnStateChangeFilterChanged(string? oldValue, string? newValue)
    {
        if (oldValue == newValue)
        {
            return;
        }
        CombatItemsView.Refresh();
    }

    private bool FilterCombatItems(object item)
    {
        if (item is not CombatItemModel combatItem)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(StateChangeFilter) &&
            !combatItem.IsStateChange.ToString().Contains(StateChangeFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

}
