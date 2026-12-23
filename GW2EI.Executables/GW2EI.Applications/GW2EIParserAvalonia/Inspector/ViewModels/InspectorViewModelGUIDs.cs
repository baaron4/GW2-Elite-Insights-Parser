using CommunityToolkit.Mvvm.ComponentModel;
using GW2EIParserAvalonia.Collections;
using GW2EIParserAvalonia.Models;

namespace GW2EIParserAvalonia.ViewModels;

internal partial class InspectorViewModel : ObservableObject
{
    public FilteredCollectionView SkillGUIDsView { get; }
    public FilteredCollectionView EffectGUIDsView { get; }
    public FilteredCollectionView MarkerGUIDsView { get; }
    public FilteredCollectionView SpeciesGUIDsView { get; }
    public FilteredCollectionView TeamGUIDsView { get; }
    public FilteredCollectionView EmoteGUIDsView { get; }
    public FilteredCollectionView TransformationGUIDsView { get; }

    // Content GUID tab filters
    [ObservableProperty]
    public partial string? ContentIdFilter { get; set; }

    [ObservableProperty]
    public partial string? ContentGuidFilter { get; set; }

    private void RefreshGUIDViews(string? oldValue, string? newValue)
    {
        if (oldValue == newValue)
        {
            return;
        }
        SkillGUIDsView.Refresh();
        EffectGUIDsView.Refresh();
        MarkerGUIDsView.Refresh();
        SpeciesGUIDsView.Refresh();
        TeamGUIDsView.Refresh();
        EmoteGUIDsView.Refresh();
        TransformationGUIDsView.Refresh();
    }

    partial void OnContentIdFilterChanged(string? oldValue, string? newValue) => RefreshGUIDViews(oldValue, newValue);

    partial void OnContentGuidFilterChanged(string? oldValue, string? newValue) => RefreshGUIDViews(oldValue, newValue);

    private bool FilterContentGUIDs(object item)
    {
        if (item is not ContentGUIDModel evt)
        {
            return false;
        }
        if (ContentIDFilter(evt.ContentID, ContentIdFilter))
        {
            return false;
        }

        if (GUIDFilter(evt.GUIDStruct, evt.GUID, ContentGuidFilter))
        {
            return false;
        }
        return true;
    }


}
