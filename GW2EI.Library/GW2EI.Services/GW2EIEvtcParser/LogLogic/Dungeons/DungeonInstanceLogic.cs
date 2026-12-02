using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.ParsedData;
using static GW2EIEvtcParser.LogLogic.LogCategories;

namespace GW2EIEvtcParser.LogLogic;

internal sealed class DungeonInstanceLogic : UnknownInstanceLogic
{
    private readonly DungeonMapInfo _dungeonMap;

    internal DungeonInstanceLogic(int triggerID, DungeonMapInfo dungeonMap) : base(triggerID)
    {
        _dungeonMap = dungeonMap;
        LogCategoryInformation.Category = LogCategory.Dungeon;
        LogCategoryInformation.SubCategory = dungeonMap.SubCategory;
        Icon = dungeonMap.Icon;
    }

    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        var combatMap = new CombatReplayMap(_dungeonMap.ReplayMapImageSize, _dungeonMap.MapRect);
        arenaDecorations.Add(new ArenaDecoration(
            (log.LogData.LogStart, log.LogData.LogEnd),
            _dungeonMap.ReplayMapImage,
            combatMap));
        return combatMap;
    }

    internal override string GetLogicName(CombatData combatData, AgentData agentData, GW2EIGW2API.GW2APIController apiController)
    {
        return _dungeonMap.Name;
    }
}
