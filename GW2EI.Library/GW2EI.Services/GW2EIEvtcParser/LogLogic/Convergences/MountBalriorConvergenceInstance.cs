using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using GW2EIGW2API;
using static GW2EIEvtcParser.LogLogic.LogCategories;
using static GW2EIEvtcParser.LogLogic.LogLogicPhaseUtils;
using static GW2EIEvtcParser.ParserHelpers.LogImages;
using static GW2EIEvtcParser.SkillIDs;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.LogLogic;

internal class MountBalriorConvergenceInstance : ConvergenceLogic
{
    public MountBalriorConvergenceInstance(int triggerID) : base(triggerID)
    {
        LogCategoryInformation.SubCategory = SubLogCategory.MountBalriorConvergence;
        LogID |= LogIDs.ConvergenceMasks.MountBalriorMask;
        Icon = InstanceIconMountBalrior;
        Extension = "mntbalrconv";
    }

    internal override string GetLogicName(CombatData combatData, AgentData agentData, GW2APIController apiController)
    {
        var mainBoss = Targets.FirstOrDefault(x => x.IsAnySpecies([TargetID.DecimaConv, TargetID.GreerConv, TargetID.UraConv]));
        var name = "Convergence: Mount Balrior";
        if (mainBoss != null)
        {
            switch (mainBoss.ID)
            {
                case (int)TargetID.GreerConv:
                    LogID |= 0x000001;
                    name += " - Greer";
                    Extension += "greer";
                    break;
                case (int)TargetID.DecimaConv:
                    LogID |= 0x000002;
                    name += " - Decima";
                    Extension += "dec";
                    break;
                case (int)TargetID.UraConv:
                    LogID |= 0x000003;
                    name += " - Ura";
                    Extension += "ura";
                    break;

            }
        }
        return name;
    }

    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        var crMap = new CombatReplayMap(new(1280, 1280),
            new(-15454, -22004, 20326, 20076));

        arenaDecorations.Add(new ArenaDecoration((log.LogData.LogStart, log.LogData.LogEnd), CombatReplayMountBalriorConvergence, crMap));
        return crMap;
    }

    internal override IReadOnlyList<TargetID> GetTargetsIDs()
    {
        return
        [
            TargetID.GreerConv,
            TargetID.GreeConv,
            TargetID.ReegConv,
            TargetID.DecimaConv,
            TargetID.UraConv,
        ];
    }

    internal override LogData.Mode GetLogMode(CombatData combatData, AgentData agentData, LogData logData)
    {
        return combatData.GetBuffApplyData(UnstableAttunementJW).Any(x => x.To.IsPlayer) ? LogData.Mode.CM : LogData.Mode.Normal;
    }

    internal override LogData.InstancePrivacyMode GetInstancePrivacyMode(CombatData combatData, AgentData agentData, LogData logData)
    {
        return combatData.GetMapIDEvent()?.MapID == MapIDs.MountBalriorPublicConvergence ? LogData.InstancePrivacyMode.Public : LogData.InstancePrivacyMode.Private;
    }

    internal override List<PhaseData> GetPhases(ParsedEvtcLog log, bool requirePhases)
    {
        var phases = GetInitialPhase(log);
        phases[0].AddTargets(Targets.Where(x => x.IsAnySpecies([TargetID.DecimaConv, TargetID.GreerConv, TargetID.UraConv])), log);
        var target = Targets.FirstOrDefault(x => x.IsAnySpecies([TargetID.DecimaConv, TargetID.GreerConv, TargetID.UraConv]));
        if (target == null)
        {
            return phases;
        }
        IReadOnlyList<Segment> hpUpdates = target.GetHealthUpdates(log);

        // Full Fight Phase
        string phaseName = "";
        string icon = "";
        bool addReegAndGree = false;
        switch (target.ID)
        {
            case (int)TargetID.DecimaConv:
                phaseName = "Full Decima";
                icon = EncounterIconDecima;
                break;
            case (int)TargetID.GreerConv:
                phaseName = "Full Greer";
                icon = EncounterIconGreer;
                addReegAndGree = true;
                break;
            case (int)TargetID.UraConv:
                phaseName = "Full Ura";
                icon = EncounterIconUra;
                break;
        }
        var fullPhase = log.LogData.CreateEncounterPhase(Math.Max(log.LogData.LogStart, target.FirstAware), Math.Min(target.LastAware, log.LogData.LogEnd), phaseName, icon).WithParentPhase(phases[0]);
        fullPhase.AddTarget(target, log);
        phases.Add(fullPhase);
        if (!requirePhases)
        {
            return phases;
        }

        // Sub Phases
        Segment start = hpUpdates.FirstOrDefault(x => x.Value <= 100.0 && x.Value != 0 && x.Start != 0);
        Segment end75 = hpUpdates.FirstOrDefault(x => x.Value < 75.0 && x.Value != 0);
        Segment start75 = hpUpdates.FirstOrDefault(x => x.Value < 75.0 && x.Value != 0 && x.Start > end75.End);
        Segment end50 = hpUpdates.FirstOrDefault(x => x.Value < 50.0 && x.Value != 0);
        Segment start50 = hpUpdates.FirstOrDefault(x => x.Value < 50.0 && x.Value != 0 && x.Start > end50.End);
        Segment end25 = hpUpdates.FirstOrDefault(x => x.Value < 25.0 && x.Value != 0);
        Segment final = hpUpdates.FirstOrDefault(x => x.Value < 25.0 && x.Start > end25.End);

        // 100-75, Warclaw, 75-50, Warclaw, 50-25, Warclaw, 25-0
        var phase1 = new SubPhasePhaseData(start.Start, Math.Min(end75.Start, log.LogData.LogEnd), "Phase 1").WithParentPhase(fullPhase);
        var phase2 = new SubPhasePhaseData(start75.Start, Math.Min(end50.Start, log.LogData.LogEnd), "Phase 2").WithParentPhase(fullPhase);
        var phase3 = new SubPhasePhaseData(start50.Start, Math.Min(end25.Start, log.LogData.LogEnd), "Phase 3").WithParentPhase(fullPhase);
        var phase4 = new SubPhasePhaseData(final.Start, Math.Min(target.AgentItem.LastAware, log.LogData.LogEnd), "Phase 4").WithParentPhase(fullPhase);
        var warclaw1 = new SubPhasePhaseData(end75.Start, Math.Min(start75.Start, log.LogData.LogEnd), "Warclaw 1").WithParentPhase(fullPhase);
        var warclaw2 = new SubPhasePhaseData(end50.Start, Math.Min(start50.Start, log.LogData.LogEnd), "Warclaw 2").WithParentPhase(fullPhase);
        var warclaw3 = new SubPhasePhaseData(end25.Start, Math.Min(final.Start, log.LogData.LogEnd), "Warclaw 3").WithParentPhase(fullPhase);

        phase1.AddTarget(target, log);
        phase2.AddTarget(target, log);
        phase3.AddTarget(target, log);
        phase4.AddTarget(target, log);
        if (addReegAndGree)
        {
            var subTitans = Targets.Where(x => x.IsAnySpecies([TargetID.GreeConv, TargetID.ReegConv])).ToList();
            fullPhase.AddTargets(subTitans, log, PhaseData.TargetPriority.Blocking);
            phase1.AddTargets(subTitans, log, PhaseData.TargetPriority.Blocking);
            phase2.AddTargets(subTitans, log, PhaseData.TargetPriority.Blocking);
            phase3.AddTargets(subTitans, log, PhaseData.TargetPriority.Blocking);
            phase4.AddTargets(subTitans, log, PhaseData.TargetPriority.Blocking);
        }
        warclaw1.AddTarget(target, log);
        warclaw2.AddTarget(target, log);
        warclaw3.AddTarget(target, log);

        phases.AddRange([phase1, phase2, phase3, phase4, warclaw1, warclaw2, warclaw3]);

        return phases;
    }

    internal override void EIEvtcParse(ulong gw2Build, EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData, IReadOnlyDictionary<uint, ExtensionHandler> extensions)
    {
        base.EIEvtcParse(gw2Build, evtcVersion, logData, agentData, combatData, extensions);

        SingleActor? ura = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.UraConv));
        ura?.OverrideName("Ura, the Steamshrieker");
    }
}
