using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using static GW2EIEvtcParser.ArcDPSEnums;
using static GW2EIEvtcParser.LogLogic.LogCategories;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.LogLogic;

internal sealed class DungeonInstanceLogic : LogLogic
{
    private readonly List<TargetID> _targetIDs = [];
    internal DungeonInstanceLogic(int triggerID) : base(triggerID)
    {
        ParseMode = ParseModeEnum.Instanced5;
        SkillMode = SkillModeEnum.PvE;
        Extension = "_dng";
        LogID |= LogIDs.LogMasks.DungeonMask;
        LogCategoryInformation.Category = LogCategory.Dungeon;
    }

    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        MapIDEvent? mapID = log.CombatData.GetMapIDEvent();
        if (mapID == null)
        {
            return base.GetCombatMapInternal(log, arenaDecorations);
        }
        DungeonMapInfo info = DungeonMaps.GetDungeon(mapID.MapID);
        var combatMap = new CombatReplayMap(info.ReplayMapImageSize, info.MapRect);
        arenaDecorations.Add(new ArenaDecoration(
            (log.LogData.LogStart, log.LogData.LogEnd),
            info.ReplayMapImage,
            combatMap));
        return combatMap;
    }

    internal override string GetLogicName(CombatData combatData, AgentData agentData, GW2EIGW2API.GW2APIController apiController)
    {
        MapIDEvent? mapEvent = combatData.GetMapIDEvent();
        if (mapEvent == null)
        {
            return "unknown dungeon";
        }

        DungeonMapInfo info = DungeonMaps.GetDungeon(mapEvent.MapID);
        LogCategoryInformation.SubCategory = info.SubCategory;
        Icon = info.Icon;
        LogID |= info.Mask;

        return info.Name;
    }

    internal override void EIEvtcParse(ulong gw2Build, EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData, IReadOnlyDictionary<uint, ExtensionHandler> extensions)
    {
        CombatItem? mapIDEvent = combatData.FirstOrDefault(x => x.IsStateChange == StateChange.MapID);


        if (mapIDEvent != null)
        {
            int mapID = MapIDEvent.GetMapID(mapIDEvent);
            DungeonMapInfo info = DungeonMaps.GetDungeon(mapID);

            _targetIDs.AddRange(info.Targets);
        }

        Targetless = _targetIDs.Count == 0;
        base.EIEvtcParse(gw2Build, evtcVersion, logData, agentData, combatData, extensions);
    }

    internal override IReadOnlyList<SpeciesIDs.TargetID> GetTargetsIDs()
    {
        return _targetIDs.Count > 0 ? _targetIDs : [TargetID.Instance];
    }
}
