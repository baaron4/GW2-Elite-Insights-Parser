using System.Numerics;
using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using GW2EIGW2API;
using static GW2EIEvtcParser.LogLogic.LogLogicPhaseUtils;
using static GW2EIEvtcParser.LogLogic.LogLogicUtils;
using static GW2EIEvtcParser.ParserHelpers.LogImages;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.LogLogic;

internal class MountBalriorInstance : MountBalrior
{
    private readonly GreerTheBlightbringer _greer;
    private readonly DecimaTheStormsinger _decima;
    private readonly UraTheSteamshrieker _ura;

    private readonly IReadOnlyList<MountBalrior> _subLogics;
    public MountBalriorInstance(int triggerID) : base(triggerID)
    {
        Icon = InstanceIconMountBalrior;
        Extension = "mntbalr";

        _greer = new GreerTheBlightbringer((int)TargetID.Greer);
        _decima = new DecimaTheStormsinger((int)TargetID.Decima);
        _ura = new UraTheSteamshrieker((int)TargetID.Ura);
        _subLogics = [_greer, _decima, _ura];

        MechanicList.Add(_greer.Mechanics);
        MechanicList.Add(_decima.Mechanics);
        MechanicList.Add(_ura.Mechanics);
    }

    internal override string GetLogicName(CombatData combatData, AgentData agentData, GW2APIController apiController)
    {
        return "Mount Balrior";
    }
    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        var crMap = new CombatReplayMap(new(800, 800), new(-21504, -21504, 24576, 24576));
        var parentCRMap = CombatReplayMap.CreateSquareMapFrom(crMap);
        arenaDecorations.Add(new ArenaDecoration((log.LogData.LogStart, log.LogData.LogEnd), CombatReplayMountBalriorRaid, crMap));
        foreach (var subLogic in _subLogics)
        {
            subLogic.GetCombatMapInternal(log, arenaDecorations, parentCRMap);
        }
        return parentCRMap;
    }
    internal override void CheckSuccess(CombatData combatData, AgentData agentData, LogData logData, IReadOnlyCollection<AgentItem> playerAgents, LogData.LogSuccessHandler successHandler)
    {
        var chest = agentData.GetStableSpeciesByID(_ura.ChestID).FirstOrDefault();
        if (chest != null)
        {
            successHandler.SetSuccess(true, chest.FirstAware);
            return;
        }
        base.CheckSuccess(combatData, agentData, logData, playerAgents, successHandler);
    }

    private List<EncounterPhaseData> HandleGreerPhases(IReadOnlyDictionary<int, List<SingleActor>> targetsByIDs, ParsedEvtcLog log, List<PhaseData> phases)
    {
        var encounterPhases = new List<EncounterPhaseData>();
        var mainPhase = phases[0];
        if (targetsByIDs.TryGetValue((int)TargetID.Greer, out var greers))
        {
            var chest = log.AgentData.GetStableSpeciesByID(_greer.ChestID).FirstOrDefault();
            var greeAndRegs = Targets.Where(x => x.IsAnySpecies([TargetID.Reeg, TargetID.Gree]));
            var protoGreelings = Targets.Where(x => x.IsSpecies(TargetID.ProtoGreerling));
            var eregs = Targets.Where(x => x.IsSpecies(TargetID.Ereg));
            int offset = 0;
            foreach (var greer in greers)
            {
                offset++;
                var greeOrReeg = greeAndRegs.FirstOrDefault(x => x.InAwareTimes(greer));
                var firstDamage = log.CombatData.GetDamageTakenData(greer.AgentItem).FirstOrDefault(x => x.HealthDamage > 0 && x.CreditedFrom.IsPlayer);
                if (firstDamage == null && greeOrReeg == null)
                {
                    // No damage and no adds, skip this encounter
                    continue;
                }
                // Start is either first aware of gree or reeg or first aware of greer (if no adds but damage)
                long start = greeOrReeg != null ? greeOrReeg.FirstAware : greer.FirstAware;
                bool success = false;
                long end = greer.LastAware;
                if (chest != null && chest.InAwareTimes(end - 500, end + 500))
                {
                    end = chest.FirstAware;
                    success = true;
                }
                var isCM = eregs.Any(x => x.InAwareTimes(start, end));
                var encounterName = (isCM ? "Godspoil Greer" : "Greer, the Blightbringer");
                var name = encounterName + (greers.Count > 0 ? " " + (offset) : "");
                greer.OverrideName(name);
                AddInstanceEncounterPhase(log, phases, encounterPhases, [greer], [.. greeAndRegs, .. protoGreelings], eregs, mainPhase, encounterName, start, end, success, _greer, isCM ? LogData.Mode.CMNoName : LogData.Mode.Normal);
            }
        }
        NumericallyRenameEncounterPhases(encounterPhases);
        return encounterPhases;
    }

    private List<EncounterPhaseData> HandleDecimaPhases(IReadOnlyDictionary<int, List<SingleActor>> targetsByIDs, ParsedEvtcLog log, List<PhaseData> phases, TargetID decimaID)
    {
        var encounterPhases = new List<EncounterPhaseData>();
        var mainPhase = phases[0];
        if (targetsByIDs.TryGetValue((int)decimaID, out var decimas))
        {
            var arenaCenter = new Vector2(-10104.5f, 13263.5f);
            var chest = log.AgentData.GetStableSpeciesByID(_decima.ChestID).FirstOrDefault();
            var conduits = TrashMobs.Where(x => x.IsAnySpecies([TargetID.EnlightenedConduit, TargetID.EnlightenedConduitCM]) && x.GetCombatReplayNonPolledPositions(log).Any(pos => (pos.XYZ.XY() - arenaCenter).LengthSquared() < 10e6)).ToList();
            foreach (var decima in decimas)
            {
                var combatConduits = conduits.Where(x => x.InAwareTimes(decima)).ToList();
                if (combatConduits.Count == 0)
                {
                    continue;
                }
                long start = combatConduits.Min(x => x.FirstAware);
                var enterCombat = log.CombatData.GetEnterCombatEvents(decima.AgentItem).FirstOrDefault();
                if (enterCombat != null)
                {
                    start = Math.Min(enterCombat.Time, start);
                }
                bool success = false;
                long end = decima.LastAware;
                if (chest != null && chest.InAwareTimes(end - 500, end + 500))
                {
                    end = chest.FirstAware;
                    success = true;
                }
                var isCM = decimaID == TargetID.DecimaCM;
                var name = isCM ? "Godsqual Decima" : "Decima, the Stormsinger";
                var mode = isCM ? LogData.Mode.CMNoName : LogData.Mode.Normal;
                if (targetsByIDs.TryGetValue((int)TargetID.TranscendentBoulder, out var boulders))
                {
                    AddInstanceEncounterPhase(log, phases, encounterPhases, [decima], boulders, [], mainPhase, name, start, end, success, _decima, mode);
                }
                else
                {
                    AddInstanceEncounterPhase(log, phases, encounterPhases, [decima], [], [], mainPhase, name, start, end, success, _decima, mode);
                }
            }
        }
        NumericallyRenameEncounterPhases(encounterPhases);
        return encounterPhases;
    }

    private List<EncounterPhaseData> HandleUraPhases(IReadOnlyDictionary<int, List<SingleActor>> targetsByIDs, ParsedEvtcLog log, List<PhaseData> phases)
    {
        var encounterPhases = new List<EncounterPhaseData>();
        var mainPhase = phases[0];
        if (targetsByIDs.TryGetValue((int)TargetID.Ura, out var uras))
        {
            long encounterThreshold = log.LogData.EvtcLogStart;
            var deterrences = log.CombatData.GetBuffData(SkillIDs.Deterrence).Where(x => x is BuffApplyEvent || x is BuffRemoveAllEvent);
            var chest = log.AgentData.GetStableSpeciesByID(_ura.ChestID).FirstOrDefault();
            int offset = 0;
            foreach (var ura in uras)
            {
                offset++;
                var enterCombat = log.CombatData.GetEnterCombatEvents(ura.AgentItem).FirstOrDefault();
                if (enterCombat == null && !log.CombatData.GetDamageTakenData(ura.AgentItem).Any(x => x.HealthDamage > 0 && x.CreditedFrom.IsPlayer))
                {
                    encounterThreshold = ura.LastAware;
                    continue;
                }
                var deterrencesToConsider = deterrences.Where(x => x.Time > encounterThreshold && x.Time < ura.LastAware);
                var activeDeterrences = new Dictionary<AgentItem, long>();
                foreach (var deterrence in deterrencesToConsider)
                {
                    if (deterrence is BuffApplyEvent)
                    {
                        activeDeterrences[deterrence.To] = deterrence.Time;
                    }
                    else
                    {
                        activeDeterrences.Remove(deterrence.To);
                    }
                    if (activeDeterrences.Count == 2)
                    {
                        break;
                    }
                }
                long start = activeDeterrences.Count == 2 ? activeDeterrences.Values.Max() : (enterCombat != null ? enterCombat.Time : ura.FirstAware);
                bool success = false;
                long end = ura.LastAware;
                if (chest != null && chest.InAwareTimes(end - 500, end + 500))
                {
                    end = chest.FirstAware;
                    success = true;
                }
                encounterThreshold = end;
                var maxHP = ura.GetHealth(log.CombatData);
                var isCM = maxHP > 70e6;
                var encounterName = (isCM ? "Godscream Ura" : "Ura, the Steamshrieker");
                var name = encounterName + (uras.Count > 0 ? " " + (offset) : "");
                ura.OverrideName(name);
                AddInstanceEncounterPhase(log, phases, encounterPhases, [ura], [], [], mainPhase, encounterName, start, end, success, _ura, isCM ? (maxHP > 100e6 ? LogData.Mode.LegendaryCM : LogData.Mode.CMNoName) : LogData.Mode.Normal);
            }
        }
        NumericallyRenameEncounterPhases(encounterPhases);
        return encounterPhases;
    }

    internal override List<PhaseData> GetPhases(ParsedEvtcLog log, bool requirePhases)
    {
        List<PhaseData> phases = GetInitialPhase(log);
        var targetsByIDs = Targets.GroupBy(x => x.ID).ToDictionary(x => x.Key, x => x.ToList());
        {
            var greerPhases = HandleGreerPhases(targetsByIDs, log, phases);
            foreach (var greerPhase in greerPhases)
            {
                var greer = greerPhase.Targets.Keys.First(x => x.IsSpecies(TargetID.Greer));
                var greeAndReeg = greerPhase.Targets.Keys.Where(x => x.IsAnySpecies([TargetID.Gree, TargetID.Reeg]));
                var ereg = greerPhase.Targets.Keys.FirstOrDefault(x => x.IsSpecies(TargetID.Ereg));
                var protoGreerlings = greerPhase.Targets.Keys.Where(x => x.IsSpecies(TargetID.ProtoGreerling));
                phases.AddRange(GreerTheBlightbringer.ComputePhases(log, greer, greeAndReeg, ereg, protoGreerlings, greerPhase, requirePhases));
            }
        }
        {
            var decimaPhases = HandleDecimaPhases(targetsByIDs, log, phases, TargetID.Decima);
            decimaPhases.AddRange(HandleDecimaPhases(targetsByIDs, log, phases, TargetID.DecimaCM));
            foreach (var decimaPhase in decimaPhases)
            {
                var decima = decimaPhase.Targets.Keys.First(x => x.IsAnySpecies([TargetID.Decima, TargetID.DecimaCM]));
                phases.AddRange(DecimaTheStormsinger.ComputePhases(log, decima, Targets, decimaPhase, requirePhases));
            }
        }
        {
            var uraPhases = HandleUraPhases(targetsByIDs, log, phases);
            foreach (var uraPhase in uraPhases)
            {
                var ura = uraPhase.Targets.Keys.First(x => x.IsSpecies(TargetID.Ura));
                phases.AddRange(UraTheSteamshrieker.ComputePhases(log, ura, uraPhase, requirePhases));
            }
        }
        return phases;
    }

    internal override List<InstantCastFinder> GetInstantCastFinders()
    {
        List<InstantCastFinder> finders = [
            .. _greer.GetInstantCastFinders(),
            .. _decima.GetInstantCastFinders(),
            .. _ura.GetInstantCastFinders()
        ];
        return finders;
    }

    internal override IReadOnlyList<TargetID> GetTrashMobsIDs()
    {
        List<TargetID> trashes = [
            .. _greer.GetTrashMobsIDs(),
            .. _decima.GetTrashMobsIDs(),
            .. _ura.GetTrashMobsIDs()
        ];
        return trashes.Distinct().ToList();
    }
    internal override IReadOnlyList<TargetID> GetTargetsIDs()
    {
        List<TargetID> targets = [
            .. _greer.GetTargetsIDs(),
            .. _decima.GetTargetsIDs(),
            .. _ura.GetTargetsIDs()
        ];
        return targets.Distinct().ToList();
    }

    internal override HashSet<TargetID> ForbidBreakbarPhasesFor()
    {
        HashSet<TargetID> forbidBreakbarPhasesFor = [
            .. _greer.ForbidBreakbarPhasesFor(),
            .. _decima.ForbidBreakbarPhasesFor(),
            .. _ura.ForbidBreakbarPhasesFor()
        ];
        return forbidBreakbarPhasesFor;
    }

    internal override IReadOnlyList<TargetID> GetFriendlyNPCIDs()
    {
        List<TargetID> friendlies = [
            .. _greer.GetFriendlyNPCIDs(),
            .. _decima.GetFriendlyNPCIDs(),
            .. _ura.GetFriendlyNPCIDs()
        ];
        return friendlies.Distinct().ToList();
    }

    internal override void EIEvtcParse(ulong gw2Build, EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData, IReadOnlyDictionary<uint, ExtensionHandler> extensions)
    {
        DecimaTheStormsinger.FindConduits(agentData, combatData);
        UraTheSteamshrieker.FindGeysers(agentData, combatData);
        UraTheSteamshrieker.FindBloodstoneShards(agentData, combatData);
        base.EIEvtcParse(gw2Build, evtcVersion, logData, agentData, combatData, extensions);
        GreerTheBlightbringer.RenameProtoGreerlings(Targets, evtcVersion);
        UraTheSteamshrieker.RenameFumarollersAndVentshotsAndShards(Targets, evtcVersion);
        UraTheSteamshrieker.RenameFumarollersAndVentshotsAndShards(TrashMobs, evtcVersion);
    }

    internal override List<BuffEvent> SpecialBuffEventProcess(CombatData combatData, SkillData skillData)
    {
        var res = new List<BuffEvent>();
        foreach (var subLogic in _subLogics)
        {
            res.AddRange(subLogic.SpecialBuffEventProcess(combatData, skillData));
        }
        return res;
    }

    internal override List<CastEvent> SpecialCastEventProcess(CombatData combatData, AgentData agentData, SkillData skillData, Dictionary<long, List<AnimatedCastEvent>> animatedCastDataByID)
    {
        var res = new List<CastEvent>();
        foreach (var subLogic in _subLogics)
        {
            res.AddRange(subLogic.SpecialCastEventProcess(combatData, agentData, skillData, animatedCastDataByID));
        }
        return res;
    }

    internal override List<HealthDamageEvent> SpecialDamageEventProcess(CombatData combatData, AgentData agentData, SkillData skillData)
    {
        var res = new List<HealthDamageEvent>();
        foreach (var subLogic in _subLogics)
        {
            res.AddRange(subLogic.SpecialDamageEventProcess(combatData, agentData, skillData));
        }
        return res;
    }

    internal override void ComputeNPCCombatReplayActors(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        base.ComputeNPCCombatReplayActors(target, log, replay);
        foreach (var logic in _subLogics)
        {
            logic.ComputeNPCCombatReplayActors(target, log, replay);
        }
    }

    internal override void ComputePlayerCombatReplayActors(PlayerActor p, ParsedEvtcLog log, CombatReplay replay)
    {
        base.ComputePlayerCombatReplayActors(p, log, replay);
        foreach (var logic in _subLogics)
        {
            logic.ComputePlayerCombatReplayActors(p, log, replay);
        }
    }

    internal override void ComputeEnvironmentCombatReplayDecorations(ParsedEvtcLog log, CombatReplayDecorationContainer environmentDecorations)
    {
        base.ComputeEnvironmentCombatReplayDecorations(log, environmentDecorations);
        foreach (var logic in _subLogics)
        {
            logic.ComputeEnvironmentCombatReplayDecorations(log, environmentDecorations);
        }
    }

    internal override void SetInstanceBuffs(ParsedEvtcLog log, List<InstanceBuff> instanceBuffs)
    {
        base.SetInstanceBuffs(log, instanceBuffs);
        foreach (var logic in _subLogics)
        {
            logic.SetInstanceBuffs(log, instanceBuffs);
        }
    }
    internal override void ComputeAchievementEligibilityEvents(ParsedEvtcLog log, Player p, List<AchievementEligibilityEvent> achievementEligibilityEvents)
    {
        base.ComputeAchievementEligibilityEvents(log, p, achievementEligibilityEvents);
        foreach (var logic in _subLogics)
        {
            logic.ComputeAchievementEligibilityEvents(log, p, achievementEligibilityEvents);
        }
    }

    internal override Dictionary<TargetID, int> GetTargetsSortIDs()
    {
        var sortIDs = new Dictionary<TargetID, int>();
        int offset = 0;
        foreach (var logic in _subLogics)
        {
            offset = AddSortIDWithOffset(sortIDs, logic.GetTargetsSortIDs(), offset);
        }
        return sortIDs;
    }

    internal override LogData.Mode GetLogMode(CombatData combatData, AgentData agentData, LogData logData)
    {
        foreach (var ura in Targets.Where(x => x.IsSpecies(TargetID.Ura)))
        {
            UraTheSteamshrieker.AdjustUraHP(ura, ura.GetHealth(combatData),
                UraTheSteamshrieker.GetHealedPhaseStartEvent(combatData, ura, logData.LogStart, logData.LogEnd) != null, combatData.GetGW2BuildEvent().Build);
        }
        return base.GetLogMode(combatData, agentData, logData);
    }
}
