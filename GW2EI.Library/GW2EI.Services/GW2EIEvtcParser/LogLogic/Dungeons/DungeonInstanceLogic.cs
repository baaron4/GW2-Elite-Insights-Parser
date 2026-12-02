using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.ParsedData;

namespace GW2EIEvtcParser.LogLogic;

internal sealed class DungeonInstanceLogic : UnknownInstanceLogic
{

    internal DungeonInstanceLogic(int triggerID) : base(triggerID) { }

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
        return info.Name;
    }
}
