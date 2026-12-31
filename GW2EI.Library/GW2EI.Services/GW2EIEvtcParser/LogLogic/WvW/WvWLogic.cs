using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.Exceptions;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using GW2EIGW2API;
using static GW2EIEvtcParser.EIData.Mechanic.MechanicSeverity;
using static GW2EIEvtcParser.LogLogic.LogCategories;
using static GW2EIEvtcParser.LogLogic.LogLogicPhaseUtils;
using static GW2EIEvtcParser.LogLogic.LogLogicTimeUtils;
using static GW2EIEvtcParser.MapIDs;
using static GW2EIEvtcParser.MechanicIDs;
using static GW2EIEvtcParser.ParserHelpers.LogImages;
using static GW2EIEvtcParser.SkillIDs;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.LogLogic;

internal class WvWLogic : LogLogic
{
    private readonly string _defaultName;
    private readonly bool _detailed;
    private bool _foundSkillMode;
    private bool _isGuildHall;
    private readonly bool _isFromInstance;
    public WvWLogic(int triggerID, bool detailed, bool full = false) : base(triggerID)
    {
        ParseMode = ParseModeEnum.WvW;
        SkillMode = SkillModeEnum.WvW;
        Icon = EncounterIconWvW;
        _detailed = detailed;
        Extension = _detailed ? "detailed_wvw" : "wvw";
        _defaultName = _detailed ? "Detailed WvW" : "World vs World";
        if (full)
        {
            Extension += "_full";
            _defaultName += " Full";
        }
        _isFromInstance = full;
        LogCategoryInformation.Category = LogCategory.WvW;
        LogID |= LogIDs.LogMasks.WvWMask;
        if (_isFromInstance)
        {
            LogID |= LogIDs.WvWMasks.FullInstanceMask;
        }
        MechanicList.Add(new MechanicGroup([
            new PlayerDamageMechanic(Mech_KillingBlowPlayer, new(Symbols.TriangleDown, Colors.Blue), new("Kllng.Blw.Player", "Killing Blows inflicted by Squad Players to enemy Players", "Killing Blows to enemy Players"), Sev0, (log, a) => {
                if (a.Type != AgentItem.AgentType.Player)
                {
                    return new List<HealthDamageEvent>();
                }
                return log.FindActor(a).GetDamageEvents(null, log); //TODO_PERF(Rennorb)
            }).UsingChecker((x, log) => x.HasKilled && (x.To.Type == AgentItem.AgentType.NonSquadPlayer || x.To.IsSpecies(TargetID.WorldVersusWorld))),
            new EnemyDamageMechanic(Mech_KillingBlowEnemy, new(Symbols.TriangleDown, Colors.Red), new("Kllng.Blw.Enemy", "Killing Blows inflicted enemy Players by Squad Players", "Killing Blows received by enemies"), Sev0, (log, a) => log.FindActor(a).GetDamageTakenEvents(null, log)) //TODO_PERF(Rennorb)
                .UsingChecker((x, log) => x.HasKilled && x.CreditedFrom.Type == AgentItem.AgentType.Player),
        ]));
    }

    internal override List<PhaseData> GetPhases(ParsedEvtcLog log, bool requirePhases)
    {
        List<PhaseData> phases = GetInitialPhase(log);
        SingleActor mainTarget = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.WorldVersusWorld)) ?? throw new MissingKeyActorsException("Main target of the fight not found");
        phases[0].AddTarget(mainTarget, log);
        if (!requirePhases)
        {
            return phases;
        }
        if (_detailed)
        {
            PhaseData detailedPhase = _isFromInstance ? log.LogData.CreateInstancePhase(phases[0].Start, phases[0].End, "Detailed Full Instance") : log.LogData.CreateEncounterPhase(phases[0].Start, phases[0].End, "Detailed Full Fight");
            detailedPhase.AddTargets(Targets, log);
            if (detailedPhase.Targets.Count != 0)
            {
                detailedPhase.RemoveTarget(mainTarget);
            }
            if (detailedPhase.Targets.Count != 0)
            {
                phases[0] = detailedPhase;
            }
        }
        if (_isFromInstance && log.CombatData.GetEvtcVersionEvent().Build >= ArcDPSEnums.ArcDPSBuilds.LogStartLogEndPerCombatSequenceOnInstanceLogs)
        {
            var fightPhases = GetEncounterPhasesBySquadCombatStartEnd(log);
            fightPhases.ForEach(x =>
            {
                x.AddTargets(phases[0].Targets.Keys, log);
                x.AddParentPhase(phases[0]);
            });
            phases.AddRange(fightPhases);
        }
        return phases;
    }

    internal override long GetLogOffset(EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData)
    {
        return GetGenericLogOffset(logData);
    }
    internal override LogData.Mode GetLogMode(CombatData combatData, AgentData agentData, LogData logData)
    {
        return LogData.Mode.NotApplicable;
    }

    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        MapIDEvent? mapID = log.CombatData.GetMapIDEvent();
        if (mapID == null)
        {
            return base.GetCombatMapInternal(log, arenaDecorations);
        }
        CombatReplayMap crMap;
        var lifespan = (log.LogData.LogStart, log.LogData.LogEnd);
        switch (mapID.MapID)
        {
            case EternalBattleground:
                crMap = new CombatReplayMap(new(954, 1000),
                    new(-36864 + 950, -36864 + 2250, 36864 + 950, 36864 + 2250),
                    new(-36864, -36864, 36864, 36864),
                    new(8958, 12798, 12030, 15870));
                arenaDecorations.Add(new ArenaDecoration(lifespan, CombatReplayEternalBattlegrounds, crMap));
                break;
            case GreenAlpineBorderland:
                crMap = new CombatReplayMap(new(697, 1000),
                    new(-30720, -43008, 30720, 43008),
                    new(-30720, -43008, 30720, 43008),
                    new(5630, 11518, 8190, 15102));
                arenaDecorations.Add(new ArenaDecoration(lifespan, CombatReplayAlpineBorderlands, crMap));
                break;
            case BlueAlpineBorderland:
                crMap = new CombatReplayMap(new(697, 1000),
                    new(-30720, -43008, 30720, 43008),
                    new(-30720, -43008, 30720, 43008),
                    new(12798, 10878, 15358, 14462));
                arenaDecorations.Add(new ArenaDecoration(lifespan, CombatReplayAlpineBorderlands, crMap));
                break;
            case RedDesertBorderland:
                crMap = new CombatReplayMap(new(1000, 1000),
                    new(-36864, -36864, 36864, 36864),
                    new(-36864, -36864, 36864, 36864),
                    new(9214, 8958, 12286, 12030));
                arenaDecorations.Add(new ArenaDecoration(lifespan, CombatReplayDesertBorderlands, crMap));
                break;
            case EdgeOfTheMists:
                crMap = new CombatReplayMap(new(3556, 3646), new(-36864, -36864, 36864, 36864));
                arenaDecorations.Add(new ArenaDecoration(lifespan, CombatReplayEdgeOfTheMists, crMap));
                break;
            default:
                crMap = base.GetCombatMapInternal(log, arenaDecorations);
                break;
        }
        var boundingCRMap = new CombatReplayMap(new(800, 800), new(0, 0, 0, 0));
        boundingCRMap.ComputeBoundingBox(log);
        LogLogicUtils.AddDefaultViewpointOnParentFromChild(boundingCRMap, crMap, LogID);
        return crMap;
    }
    internal override string GetLogicName(CombatData combatData, AgentData agentData, GW2APIController apiController)
    {
        MapIDEvent? mapEvent = combatData.GetMapIDEvent();
        if (mapEvent == null)
        {
            return _defaultName;
        }
        switch (mapEvent.MapID)
        {
            case EternalBattleground:
                LogCategoryInformation.SubCategory = SubLogCategory.EternalBattlegrounds;
                LogID |= LogIDs.WvWMasks.EternalBattlegroundsMask;
                Icon = InstanceIconEternalBattlegrounds;
                return _defaultName + " - Eternal Battlegrounds";
            case GreenAlpineBorderland:
                LogCategoryInformation.SubCategory = SubLogCategory.GreenAlpineBorderlands;
                LogID |= LogIDs.WvWMasks.GreenAlpineBorderlandsMask;
                Icon = InstanceIconGreenBorderlands;
                return _defaultName + " - Green Alpine Borderlands";
            case BlueAlpineBorderland:
                LogCategoryInformation.SubCategory = SubLogCategory.BlueAlpineBorderlands;
                LogID |= LogIDs.WvWMasks.BlueAlpineBorderlandsMask;
                Icon = InstanceIconBlueBorderlands;
                return _defaultName + " - Blue Alpine Borderlands";
            case RedDesertBorderland:
                LogCategoryInformation.SubCategory = SubLogCategory.RedDesertBorderlands;
                LogID |= LogIDs.WvWMasks.RedDesertBorderlandsMask;
                Icon = InstanceIconRedBorderlands;
                return _defaultName + " - Red Desert Borderlands";
            case ObsidianSanctum:
                LogCategoryInformation.SubCategory = SubLogCategory.ObsidianSanctum;
                LogID |= LogIDs.WvWMasks.ObsidianSanctumMask;
                Icon = InstanceIconEternalBattlegrounds;
                return _defaultName + " - Obsidian Sanctum";
            case EdgeOfTheMists:
                LogCategoryInformation.SubCategory = SubLogCategory.EdgeOfTheMists;
                LogID |= LogIDs.WvWMasks.EdgeOfTheMistsMask;
                return _defaultName + " - Edge of the Mists";
            case ArmisticeBastion:
                LogCategoryInformation.SubCategory = SubLogCategory.ArmisticeBastion;
                LogID |= LogIDs.WvWMasks.ArmisticeBastionMask;
                Icon = InstanceIconEternalBattlegrounds;
                return _defaultName + " - Armistice Bastion";
            case GildedHollow1:
            case GildedHollow2:
            case GildedHollow3:
            case GildedHollow4:
            case GildedHollow5:
                _isGuildHall = true;
                LogCategoryInformation.SubCategory = SubLogCategory.GuildHall;
                LogID |= LogIDs.WvWMasks.GildedHollowMask;
                Extension = _detailed ? "detailed_gh" : "gh";
                if (!_foundSkillMode)
                {
                    SkillMode = SkillModeEnum.PvE;
                }
                //Icon = InstanceIconEternalBattlegrounds;
                return (_detailed ? "Detailed " : "") + "Gilded Hollow";
            case LostPrecipice1:
            case LostPrecipice2:
            case LostPrecipice3:
            case LostPrecipice4:
            case LostPrecipice5:
                _isGuildHall = true;
                LogCategoryInformation.SubCategory = SubLogCategory.GuildHall;
                LogID |= LogIDs.WvWMasks.LostPrecipiceMask;
                Extension = _detailed ? "detailed_gh" : "gh";
                if (!_foundSkillMode)
                {
                    SkillMode = SkillModeEnum.PvE;
                }
                //Icon = InstanceIconEternalBattlegrounds;
                return (_detailed ? "Detailed " : "") + "Lost Precipice";
            case WindsweptHaven1:
            case WindsweptHaven2:
            case WindsweptHaven3:
            case WindsweptHaven4:
            case WindsweptHaven5:
                _isGuildHall = true;
                LogCategoryInformation.SubCategory = SubLogCategory.GuildHall;
                LogID |= LogIDs.WvWMasks.WindsweptHavenMask;
                Extension = _detailed ? "detailed_gh" : "gh";
                if (!_foundSkillMode)
                {
                    SkillMode = SkillModeEnum.PvE;
                }
                //Icon = InstanceIconEternalBattlegrounds;
                return (_detailed ? "Detailed " : "") + "Windswept Haven";
            case IsleOfReflection1:
            case IsleOfReflection2:
            case IsleOfReflection3:
            case IsleOfReflection4:
            case IsleOfReflection5:
                _isGuildHall = true;
                LogCategoryInformation.SubCategory = SubLogCategory.GuildHall;
                LogID |= LogIDs.WvWMasks.IsleOfReflectionMask;
                Extension = _detailed ? "detailed_gh" : "gh";
                if (!_foundSkillMode)
                {
                    SkillMode = SkillModeEnum.PvE;
                }
                //Icon = InstanceIconEternalBattlegrounds;
                return (_detailed ? "Detailed " : "") + "Isle of Reflection";
            default:
                var map = apiController.GetAPIMap(mapEvent.MapID);
                if (map != null)
                {
                    return (_detailed ? "Detailed " : "") + map.Name;
                }
                break;
        }
        return _defaultName;
    }

    internal override void SetInstanceBuffs(ParsedEvtcLog log, List<InstanceBuff> instanceBuffs)
    {
        base.SetInstanceBuffs(log, instanceBuffs);
        if (_isGuildHall)
        {
            var encounterPhases = log.LogData.GetEncounterPhases(log);
            long[] usedModes = [GuildHallPvEMode, GuildHallsPvPMode, GuildHallWvWMode];
            foreach (var encounterPhase in encounterPhases)
            {
                long end = encounterPhase.Success ? encounterPhase.End : (encounterPhase.End + encounterPhase.Start) / 2;
                foreach (long buffID in usedModes)
                {
                    int modeStack = (int)log.PlayerList.Select(x =>
                    {
                        if (x.GetBuffGraphs(log).TryGetValue(buffID, out var graph))
                        {
                            return graph.Values.Where(y => y.Intersects(encounterPhase.Start, end)).Max(y => y.Value);
                        }
                        else
                        {
                            return 0;
                        }
                    }).Max();
                    if (modeStack > 0)
                    {
                        instanceBuffs.Add(new(log.Buffs.BuffsByIDs[buffID], 1, encounterPhase));
                    }
                }
            }
        }
    }

    internal override void CheckSuccess(CombatData combatData, AgentData agentData, LogData logData, IReadOnlyCollection<AgentItem> playerAgents, LogData.LogSuccessHandler successHandler)
    {
        successHandler.SetSuccess(true, logData.LogEnd);
    }

    internal override void EIEvtcParse(ulong gw2Build, EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData, IReadOnlyDictionary<uint, ExtensionHandler> extensions)
    {
        AgentItem dummyAgent = agentData.AddCustomNPCAgent(logData.LogStart, logData.LogEnd, _detailed ? "Dummy PvP Agent" : "Enemy Players", ParserHelper.Spec.NPC, TargetID.WorldVersusWorld, true);
        CombatItem? modeEvent = combatData.FirstOrDefault(x => (x.IsBuffApplyEvent() || x.IsBuffRemoveEvent()) && (x.SkillID == GuildHallPvEMode || x.SkillID == GuildHallsPvPMode || x.SkillID == GuildHallWvWMode));
        if (modeEvent != null)
        {
            _foundSkillMode = true;
            switch ((long)modeEvent.SkillID)
            {
                case GuildHallPvEMode:
                    SkillMode = SkillModeEnum.PvE;
                    break;
                case GuildHallsPvPMode:
                    SkillMode = SkillModeEnum.sPvP;
                    break;
                case GuildHallWvWMode:
                    SkillMode = SkillModeEnum.WvW;
                    break;
            }
        }
        base.EIEvtcParse(gw2Build, evtcVersion, logData, agentData, combatData, extensions);
        // Handle non squad players
        IReadOnlyList<AgentItem> aList = agentData.GetAgentByType(AgentItem.AgentType.NonSquadPlayer);
        //
        var auxTargets = new List<SingleActor>(aList.Count);
        var auxFriendlies = new List<SingleActor>(aList.Count);
        foreach (AgentItem a in aList)
        {
            var nonSquadPlayer = new PlayerNonSquad(a);
            List<SingleActor> actorListToFill = nonSquadPlayer.IsFriendlyPlayer ? auxFriendlies : auxTargets;
            actorListToFill.Add(nonSquadPlayer);
        }
        _nonSquadFriendlies.AddRange(auxFriendlies.OrderBy(x => (int)x.Spec).ThenBy(x => x.AgentItem.InstID));
        //
        if (!_detailed)
        {
            var enemyPlayerList = auxTargets;
            var enemyPlayerDicts = enemyPlayerList.GroupBy(x => x.AgentItem.Agent).ToDictionary(x => x.Key, x => x.ToList());
            foreach (CombatItem c in combatData)
            {
                if (c.IsDamageEvent(extensions))
                {
                    if (enemyPlayerDicts.TryGetValue(c.SrcAgent, out var srcs))
                    {
                        foreach (SingleActor src in srcs)
                        {
                            if (c.SrcMatchesAgent(src.AgentItem, extensions))
                            {
                                c.OverrideSrcAgent(dummyAgent);
                                break;
                            }
                        }
                    }
                    if (enemyPlayerDicts.TryGetValue(c.DstAgent, out var dsts))
                    {
                        foreach (SingleActor dst in dsts)
                        {
                            if (c.DstMatchesAgent(dst.AgentItem, extensions))
                            {
                                c.OverrideDstAgent(dummyAgent);
                                break;
                            }
                        }
                    }
                }
            }
        }
        else
        {
            _targets.AddRange(auxTargets.OrderBy(x => (int)x.Spec).ThenBy(x => x.AgentItem.InstID));
        }
        FinalizeComputeLogTargets();
    }

    internal override IReadOnlyList<TargetID> GetTargetsIDs()
    {
        return new[] { TargetID.WorldVersusWorld };
    }

    internal override void ComputeEnvironmentCombatReplayDecorations(ParsedEvtcLog log, CombatReplayDecorationContainer environmentDecorations)
    {
        base.ComputeEnvironmentCombatReplayDecorations(log, environmentDecorations);
        var wvwObjectiveStatusEvents = log.CombatData.GetWvWObjectStatusEvents();
        var map = log.LogData.Logic.GetCombatReplayMap(log);
        foreach (var objectiveStatusEvent in wvwObjectiveStatusEvents)
        {
            var position = objectiveStatusEvent.GetPosition(map);
            var positionConnector = new PositionConnector(position);
            for (var i = 0; i < objectiveStatusEvent.Owners.Count - 1; i++)
            {
                var (TeamID, Time) = objectiveStatusEvent.Owners[i];
                var nextOwner = objectiveStatusEvent.Owners[i + 1];
                environmentDecorations.Add(new IconDecoration(objectiveStatusEvent.GetIcon(log, TeamID), 30, 1.0f, (Time, nextOwner.Time), positionConnector));
            }
            {
                var (TeamID, Time) = objectiveStatusEvent.Owners[^1];
                environmentDecorations.Add(new IconDecoration(objectiveStatusEvent.GetIcon(log, TeamID), 30, 1.0f, (Time, log.LogData.LogEnd), positionConnector));
            }
        }
    }
}
