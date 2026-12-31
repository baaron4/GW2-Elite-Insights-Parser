using System.Numerics;
using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.Exceptions;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using GW2EIEvtcParser.ParserHelpers;
using static GW2EIEvtcParser.AchievementEligibilityIDs;
using static GW2EIEvtcParser.ArcDPSEnums;
using static GW2EIEvtcParser.EIData.Mechanic.MechanicSeverity;
using static GW2EIEvtcParser.LogLogic.LogLogicPhaseUtils;
using static GW2EIEvtcParser.LogLogic.LogLogicTimeUtils;
using static GW2EIEvtcParser.LogLogic.LogLogicUtils;
using static GW2EIEvtcParser.MechanicIDs;
using static GW2EIEvtcParser.ParserHelpers.LogImages;
using static GW2EIEvtcParser.SkillIDs;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.LogLogic;

internal class GreerTheBlightbringer : MountBalrior
{
    private static readonly long[] ReflectableProjectiles = [BlobOfBlight, BlobOfBlight2, ScatteringSporeblast, RainOfSpores]; // Legacy, no longer reflectable.
    private static readonly long[] Boons =
    [
        Aegis, Alacrity, Fury, Might, Protection, Quickness, Regeneration, Resistance, Resolution, Stability, Swiftness, Vigor
    ];

    internal readonly MechanicGroup Mechanics = new([
            new MechanicGroup([
                new PlayerSrcHealthDamageHitMechanic(ReflectableProjectiles, Mech_GreerReflectableProjectilesGreer, new(Symbols.YDown, Colors.Pink), new("ProjRefl.Greer.H", "Reflected projectiles have hit Greer", "Reflected Projectile Hit (Greer)"), Sev0)
                    .UsingChecker((hde, log) => hde.To.IsSpecies(TargetID.Greer))
                    .WithBuilds(GW2Builds.November2024MountBalriorRelease, GW2Builds.December2024MountBalriorNerfs),
                new PlayerSrcHealthDamageHitMechanic(ReflectableProjectiles, Mech_GreerReflectableProjectilesReeg, new(Symbols.YDown, Colors.Purple), new("ProjRefl.Reeg.H", "Reflected projectiles have hit Reeg", "Reflected Projectile Hit (Reeg)"), Sev1)
                    .UsingChecker((hde, log) => hde.To.IsSpecies(TargetID.Reeg))
                    .WithBuilds(GW2Builds.November2024MountBalriorRelease, GW2Builds.December2024MountBalriorNerfs),
                new PlayerSrcHealthDamageHitMechanic(ReflectableProjectiles, Mech_GreerReflectableProjectilesGree, new(Symbols.YDown, Colors.LightPurple), new("ProjRefl.Gree.H", "Reflected projectiles have hit Gree", "Reflected Projectile Hit (Gree)"), Sev1)
                    .UsingChecker((hde, log) => hde.To.IsSpecies(TargetID.Gree))
                    .WithBuilds(GW2Builds.November2024MountBalriorRelease, GW2Builds.December2024MountBalriorNerfs),
            ]),
            new MechanicGroup([
                new PlayerDstHealthDamageHitMechanic([RotTheWorld, RotTheWorldCM], Mech_RotTheWorld, new(Symbols.Star, Colors.Teal), new("RotWorld.H", "Hit by Rot the World (Breakbar AoEs)", "Rot the World Hit"), Sev2, 50),
                new MechanicGroup([
                    new PlayerDstHealthDamageHitMechanic([EruptionOfRot, EruptionOfRot2, EruptionOfRot3, EruptionOfRot4, EruptionOfRot5, EruptionOfRot6], Mech_EruptionOfRot, new(Symbols.Hexagram, Colors.GreenishYellow), new("ErupRot.H", "Hit by Eruption of Rot", "Eruption of Rot Hit"), Sev2),
                    new PlayerDstHealthDamageHitMechanic([RotEruption, RotEruptionCM], Mech_RotEruption, new(Symbols.TriangleSEOpen, Colors.DarkBlue), new("RotErup", "Hit by Rot Eruption", "Rot Eruption Hit"), Sev2),
                    new PlayerDstBuffApplyMechanic(EruptionOfRotBuff, Mech_EruptionOfRootStood, new(Symbols.StarTriangleDown, Colors.LightBrown), new("ErupRot.S", "Stood in Eruption of Rot (Green)", "Stood in Eruption of Rot"), Sev2),
                    new PlayerDstBuffApplyMechanic(EruptionOfRotBuff, Mech_EruptionOfRootDowned, new(Symbols.StarTriangleDownOpen, Colors.LightBrown), new("ErupRot.Dwn", "Downed by stacking Eruption of Rot (Green)", "Downed by Eruption of Rot"), Sev0)
                        .UsingChecker((bae, log) => bae.To.IsDowned(log, bae.Time)),
                    new PlayerDstEffectMechanic([EffectGUIDs.GreerEruptionOfRotGreen, EffectGUIDs.GreerEruptionOfRotGreen2, EffectGUIDs.GreerEruptionofRotGreen3], Mech_EruptionOfRootTarget, new(Symbols.Circle, Colors.Green), new("ErupRot.T", "Targeted by Eruption of Rot (Green)", "Eruption of Rot (Green)"), Sev1),
                ]),
                new PlayerDstHealthDamageHitMechanic([RipplesOfRot, RipplesOfRot2, RipplesOfRotCM, RipplesOfRotCM2], Mech_RipplesOfRot, new(Symbols.StarSquareOpenDot, Colors.Chocolate), new("RippRot.H", "Hit by Ripples of Rot", "Ripples of Rot Hit"), Sev1),
                new PlayerDstBuffApplyMechanic(PlagueRot, Mech_PlagueRot, new(Symbols.YDown, Colors.DarkRed), new("PlagueRot", "Received Plague Rot", "Plague Rot"), Sev0),
                new MechanicGroup([
                    new AchievementEligibilityMechanic(Ach_Unplagued, Mech_UnplaguedLost, new(Symbols.YDown, Colors.DarkYellow), new("Unplagued.Achiv.L", "Achievement Eligibility: Guaranteed Plague Free Lost", "Achiv Unplagued Lost"))
                        .UsingChecker((evt, log) => evt.Lost),
                    new AchievementEligibilityMechanic(Ach_Unplagued, Mech_UnplaguedKept, new(Symbols.YDown, Colors.Yellow), new("Unplagued.Achiv.K", "Achievement Eligibility: Guaranteed Plague Free Kept", "Achiv Unplagued Kept"))
                        .UsingChecker((evt, log) => !evt.Lost)
                ]),
            ]),
            new MechanicGroup([
                new PlayerDstHealthDamageHitMechanic([RakeTheRot, RakeTheRot2, RakeTheRot3], Mech_RakeTheRot, new(Symbols.PentagonOpen, Colors.LightBlue), new("Rake.H", "Hit by Rake the Rot", "Rake the Rot Hit"), Sev0)
                    .UsingBuffChecker(Stability, false),
                new PlayerDstHealthDamageHitMechanic([SweepTheMold, SweepTheMold2, SweepTheMold3], Mech_SweepTheMold, new(Symbols.PentagonOpen, Colors.Blue), new("Sweep.H", "Hit by Sweep the Mold", "Sweep the Mold Hit"), Sev0)
                    .UsingBuffChecker(Stability, false),
                new PlayerDstHealthDamageHitMechanic([StompTheGrowth, StompTheGrowth2, StompTheGrowth3], Mech_StompTheGrowth, new(Symbols.CircleOpen, Colors.LightOrange), new("Stomp.H", "Hit by Stomp the Growth", "Stomp the Growth Hit"), Sev2),
                new PlayerDstHealthDamageHitMechanic(WaveOfCorruption, Mech_WaveOfCorruption, new(Symbols.HourglassOpen, Colors.LightRed), new("WaveCor.H", "Hit by Wave of Corruption", "Wave of Corruption Hit"), Sev1),
            ]),
            new MechanicGroup([
                new PlayerDstHealthDamageHitMechanic([SeedsOfDecay, SeedsOfDecay2, SeedsOfDecay3], Mech_SeedsOfDecay, new(Symbols.TriangleLeftOpen, Colors.Sand), new("SeedsDec.H", "Hit by Seeds of Decay (Greer's Armor Falling)", "Seeds of Decay Hit"), Sev3),
                new PlayerDstHealthDamageHitMechanic([CageOfDecay, CageOfDecay2, CageOfDecay3, CageOfDecay4, CageOfDecay5], Mech_CageOfDecay, new(Symbols.Hourglass, Colors.LightPurple), new("Cage.H", "Hit by Cage of Decay", "Cage of Decay Hit"), Sev1, 50),
            ]),
            new EnemyCastStartMechanic(TheWorldEndsInDecay, Mech_WorldEndsInDecay, new(Symbols.X, Colors.DarkRed), new("Enrage", "The World Ends in Decay (Enrage)", "The World Ends in Decay (Enrage)"), Sev0),
            new MechanicGroup([
                new PlayerDstHealthDamageHitMechanic([RainOfSpores, RainOfSpores2], Mech_RainOfSpores, new(Symbols.Hexagon, Colors.Green), new("RainSpore.H", "Hit by Rain of Spores", "Rain of Spores Hit"), Sev0, 50),
                new PlayerDstHealthDamageHitMechanic([ScatteringSporeblast, ScatteringSporeblast2], Mech_ScatteringSporeblast, new(Symbols.SquareOpen, Colors.GreenishYellow), new("ScatSpore.H", "Hit by Scattering Sporeblast", "Scattering Sporeblast Hit"), Sev1, 50),
            ]),
            new MechanicGroup([
                new PlayerDstBuffApplyMechanic(InfectiousRotBuff, Mech_InfectiousRot, new(Symbols.CircleX, Colors.Red), new("InfRot.T", "Targeted by Infectious Rot (Hit by Noxious Blight)", "Infectious Rot Target"), Sev0),
                new PlayerDstHealthDamageHitMechanic([NoxiousBlight, NoxiousBlight2, NoxiousBlightCM, NoxiousBlightCM2], Mech_NoxiousBlight, new(Symbols.TriangleNEOpen, Colors.DarkPink), new("NoxBlight.H", "Hit by Noxious Blight", "Noxious Blight Hit"), Sev1),
            ]),
            new PlayerDstHealthDamageHitMechanic([EnfeeblingMiasma, EnfeeblingMiasma2, EnfeeblingMiasma3, EnfeeblingMiasma4], Mech_EnfeeblingMiasma, new(Symbols.TriangleDown, Colors.LightPurple), new("EnfMiasma.H", "Hit by Enfeebling Miasma", "Enfeebling Miasma Hit"), Sev1),
            new PlayerDstHealthDamageHitMechanic([AuraOfCorruptionDamage_ReegGreeEreg, AuraOfCorruptionDamage_Greer], Mech_AuraOfCorruption, new(Symbols.CircleOpenDot, Colors.Purple), new("AuraCorr.H", "Hit by Aura of Corruption (Hitbox)", "Aura of Corruption Hit"), Sev3),
            new MechanicGroup([
                new PlayerDstHealthDamageHitMechanic([BlobOfBlight, BlobOfBlight2, BlobOfBlight3], Mech_BlobOfBlight, new(Symbols.Star, Colors.CobaltBlue), new("BlobBlight.H", "Hit by Blob of Blight", "Blob of Blight Hit"), Sev0),
                new PlayerDstBuffApplyMechanic(TargetBuff, Mech_BlobOfBlightTarget, new(Symbols.CircleXOpen, Colors.LightBlue), new("BlobBlight.T", "Targeted by Blob of Blight", "Blob of Blight Target"), Sev1),
            ]),
            new PlayerDstBuffRemoveMechanic(Boons, Mech_BoonsCorruptedGreer, new(Symbols.Octagon, Colors.Purple), new("BoonCorrupt", "Boons corrupted (any)", "Boons Corrupted"), Sev0, 100)
                .UsingChecker((brae, log) => brae.By.IsAnySpecies([(int)TargetID.Greer, (int)TargetID.Gree, (int)TargetID.Reeg, (int)TargetID.Ereg])),
            new MechanicGroup([
                new PlayerSrcBuffApplyMechanic(EmpoweredGreer, Mech_EmpoweredGreerEncounterReflect, new(Symbols.YUp, Colors.DarkRed), new("Empowered.Rfl", "Reflected empowering orb back to target", "Empowered Enemy"), Sev0),
                new EnemyDstBuffApplyMechanic(EmpoweredGreer, Mech_EmpoweredGreerEncounter, new(Symbols.YUp, Colors.Red), new("Empowered", "Gained Empowered", "Empowered"), Sev0),
                new EnemySrcEnemyDstBuffApplyMechanic(EmpoweredGreer, Mech_EmpoweredGreer, new(Symbols.Y, Colors.Red), new("Empowered.Gr", "Greer Gained Empowered", "Greer Empowered"), Sev0)
                    .UsingChecker((brae, log) => brae.To.IsSpecies(TargetID.Greer)),
                new EnemySrcEnemyDstBuffApplyMechanic(EmpoweredGreer, Mech_EmpoweredEreg, new(Symbols.YRight, Colors.Red), new("Empowered.E", "Ereg Gained Empowered", "Ereg Empowered"), Sev0)
                    .UsingChecker((brae, log) => brae.To.IsSpecies(TargetID.Ereg)),
                new EnemySrcEnemyDstBuffApplyMechanic(EmpoweredGreer, Mech_EmpoweredGree, new(Symbols.YLeft, Colors.Red), new("Empowered.Ge", "Gree Gained Empowered", "Gree Empowered"), Sev0)
                    .UsingChecker((brae, log) => brae.To.IsSpecies(TargetID.Gree)),
                new EnemySrcEnemyDstBuffApplyMechanic(EmpoweredGreer, Mech_EmpoweredReeg, new(Symbols.YDown, Colors.Red), new("Empowered.R", "Reeg Gained Empowered", "Reeg Empowered"), Sev0)
                    .UsingChecker((brae, log) => brae.To.IsSpecies(TargetID.Reeg)),
            ]),
        ]);

    public GreerTheBlightbringer(int triggerID) : base(triggerID)
    {
        MechanicList.Add(Mechanics);
        Extension = "greer";
        Icon = EncounterIconGreer;
        ChestID = ChestID.GreersChest;
        LogCategoryInformation.InSubCategoryOrder = 0;
        LogID |= 0x000001;
    }
    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        var crMap = new CombatReplayMap(
                        new(1912, 1845),
                        new(11300, -10621, 18374, -3794));
        AddArenaDecorationsPerEncounter(log, arenaDecorations, LogID, CombatReplayGreerTheBlightbringer, crMap, parentMap);
        return crMap;
    }

    internal override IReadOnlyList<TargetID> GetTargetsIDs()
    {
        return
        [
            TargetID.Greer,
            TargetID.Gree,
            TargetID.Reeg,
            TargetID.Ereg,
            TargetID.ProtoGreerling,
        ];
    }

    internal override Dictionary<TargetID, int> GetTargetsSortIDs()
    {
        return new Dictionary<TargetID, int>()
        {
            { TargetID.Greer, 0 },
            { TargetID.Gree, 1 },
            { TargetID.Reeg, 1 },
            { TargetID.Ereg, 1 },
            { TargetID.ProtoGreerling, 2 },
        };
    }

    internal override IReadOnlyList<TargetID> GetTrashMobsIDs()
    {
        return
        [
            TargetID.EmpoweringBeast,
        ];
    }

    internal override long GetLogOffset(EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData)
    {
        long startToUse = GetGenericLogOffset(logData);
        CombatItem? logStartNPCUpdate = combatData.FirstOrDefault(x => x.IsStateChange == StateChange.LogNPCUpdate);
        if (logStartNPCUpdate != null)
        {
            var greer = GetLogStartNPCUpdateMatchingAgent(agentData, logStartNPCUpdate.Time, (int)TargetID.Greer, logStartNPCUpdate.DstAgent);
            var gree = agentData.GetStableSpeciesByID(TargetID.Gree).FirstOrDefault(x => x.InAwareTimes(greer));
            var reeg = agentData.GetStableSpeciesByID(TargetID.Reeg).FirstOrDefault(x => x.InAwareTimes(greer));
            if (gree == null || reeg == null)
            {
                CombatItem? firstDamageEvent = combatData.FirstOrDefault(x => (x.SrcMatchesAgent(greer) || x.DstMatchesAgent(greer)) && x.IsNonZeroDamageEvent() && x.Time >= logStartNPCUpdate.Time - ParserHelper.ServerDelayConstant);
                if (firstDamageEvent == null)
                {
                    // No reeg or gree, no damage events for greer, use log end as offset as encounter did not actually ever start
                    return logData.EvtcLogEnd;
                }
                return greer.FirstAware;
            }
            return Math.Min(gree.FirstAware, reeg.FirstAware);
        }
        return startToUse;
    }

    internal static void RenameProtoGreerlings(IReadOnlyList<SingleActor> targets, EvtcVersionEvent evtcVersion)
    {
        if (evtcVersion.Build < ArcDPSBuilds.AgentInfoAdded)
        {
            foreach (SingleActor target in targets)
            {
                if (target.IsSpecies(TargetID.ProtoGreerling))
                {
                    target.OverrideName("Champion " + target.Character);
                }
            }
        }
    }

    internal override void EIEvtcParse(ulong gw2Build, EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData, IReadOnlyDictionary<uint, ExtensionHandler> extensions)
    {
        base.EIEvtcParse(gw2Build, evtcVersion, logData, agentData, combatData, extensions);
        RenameProtoGreerlings(Targets, evtcVersion);
    }

    internal override LogData.Mode GetLogMode(CombatData combatData, AgentData agentData, LogData logData)
    {
        SingleActor greer = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.Greer)) ?? throw new MissingKeyActorsException("Greer not found");
        SingleActor? ereg = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.Ereg));
        if (ereg != null)
        {
            greer.OverrideName("Godspoil Greer");
            return LogData.Mode.CMNoName;
        }
        return LogData.Mode.Normal;
    }

    private static void SetPhaseNameForHP(PhaseData damageImmunityPhase, double hpPercent)
    {
        damageImmunityPhase.Name = hpPercent switch
        {
            > 81 => "100% - 80%",
            > 66 => "80% - 65%",
            > 51 => "65% - 50%",
            > 36 => "50% - 35%",
            > 21 => "35% - 20%",
            _ => "20% - 0%"
        };
    }

    private static void AddMainTitansToPhase(PhaseData phase, SingleActor? greer, IEnumerable<SingleActor> greeAndReg, SingleActor? ereg, ParsedEvtcLog log)
    {
        phase.AddTarget(greer, log);
        phase.AddTargets(greeAndReg, log, PhaseData.TargetPriority.Blocking);
        phase.AddTarget(ereg, log, PhaseData.TargetPriority.NonBlocking);
    }
    internal static IReadOnlyList<SubPhasePhaseData> ComputePhases(ParsedEvtcLog log, SingleActor greer, IEnumerable<SingleActor> greeAndReeg, SingleActor? ereg, IEnumerable<SingleActor> protoGreerlings, EncounterPhaseData encounterPhase, bool requirePhases)
    {
        if (!requirePhases)
        {
            return [];
        }
        var phases = new List<SubPhasePhaseData>(encounterPhase.IsCM ? 14 : 11);
        // In shield bubble phases
        phases.AddRange(GetSubPhasesByCast(log, InvulnerableBarrier, greer, true, true, encounterPhase.Start, encounterPhase.End, 3000));
        var mainPhases = new List<SubPhasePhaseData>(3);
        for (int i = 0; i < phases.Count; i++)
        {
            var phaseIndex = i + 1;
            var phase = phases[i];
            if (phaseIndex % 2 == 0)
            {
                phase.Name = "Split " + (phaseIndex) / 2;
                phase.AddParentPhase(encounterPhase);
                phase.AddTargets(greeAndReeg, log);
                phase.AddTargets([greer, ereg], log, PhaseData.TargetPriority.NonBlocking);
            }
            else
            {
                mainPhases.Add(phase);
                phase.AddParentPhase(encounterPhase);
                phase.Name = "Phase " + (phaseIndex + 1) / 2;
                AddMainTitansToPhase(phase, greer, greeAndReeg, ereg, log);
            }
        }
        // Generic in between damage immunity phases handling
        var damageImmunityPhases = GetSubPhasesByInvul(log, [DamageImmunity1, DamageImmunity2], greer, false, true, encounterPhase.Start, encounterPhase.End);
        foreach (var damageImmunityPhase in damageImmunityPhases)
        {
            damageImmunityPhase.AddParentPhases(mainPhases);
            var currentMainPhase = phases.LastOrDefault(x => x.Start <= damageImmunityPhase.Start && x.Name.Contains("Phase"));
            var hpAtStart = greer.GetCurrentHealthPercent(log, damageImmunityPhase.Start);
            if (currentMainPhase != null)
            {
                if (currentMainPhase.End > damageImmunityPhase.End)
                {
                    AddMainTitansToPhase(damageImmunityPhase, greer, greeAndReeg, ereg, log);
                    phases.Add(damageImmunityPhase);
                    SetPhaseNameForHP(damageImmunityPhase, hpAtStart);
                }
                else
                {
                    var beforeShieldPhase = new SubPhasePhaseData(damageImmunityPhase.Start, currentMainPhase.End);
                    beforeShieldPhase.AddParentPhases(mainPhases);
                    SetPhaseNameForHP(beforeShieldPhase, hpAtStart);
                    AddMainTitansToPhase(beforeShieldPhase, greer, greeAndReeg, ereg, log);
                    phases.Add(beforeShieldPhase);
                    var nextMainPhase = phases.FirstOrDefault(x => x.Start >= damageImmunityPhase.Start && x.Name.Contains("Phase"));
                    if (nextMainPhase != null)
                    {
                        var afterShieldPhase = new SubPhasePhaseData(nextMainPhase.Start, damageImmunityPhase.End);
                        afterShieldPhase.AddParentPhases(mainPhases);
                        SetPhaseNameForHP(afterShieldPhase, greer.GetCurrentHealthPercent(log, afterShieldPhase.Start));
                        AddMainTitansToPhase(afterShieldPhase, greer, greeAndReeg, ereg, log);
                        phases.Add(afterShieldPhase);
                    }
                }
            }
        }
        // Enrage handling, greer gets damage immunity again, remove that
        var lastPhase = phases.Last();
        if (log.CombatData.GetAnimatedCastData(TheWorldEndsInDecay).Any(x => lastPhase.Start >= x.Time && x.Time >= encounterPhase.Start))
        {
            phases.Remove(lastPhase);
        }
        // Below 20% CM phases handling
        if (encounterPhase.IsCM && greer.GetBuffStatus(log, DamageImmunity3).Any(x => x.Value > 0))
        {
            var finalPhases = GetSubPhasesByInvul(log, DamageImmunity3, greer, true, true, encounterPhase.Start, encounterPhase.End);
            var finalHPPhase = phases.Last();
            if (finalPhases.Count > 0)
            {
                var p20Percent10PercentPhase = finalPhases[0];
                p20Percent10PercentPhase.AddParentPhase(finalHPPhase);
                p20Percent10PercentPhase.OverrideStart(finalHPPhase.Start);
                p20Percent10PercentPhase.Name = "20% - 10%";
                AddMainTitansToPhase(p20Percent10PercentPhase, greer, greeAndReeg, ereg, log);
                phases.Add(finalPhases[0]);
                var protoPhases = 0;
                var below10Phases = 0;
                for (var i = 1; i < finalPhases.Count; i++)
                {
                    var phase = finalPhases[i];
                    phase.AddParentPhase(finalHPPhase);
                    if (i % 2 == 1)
                    {
                        phase.Name = "Proto Greer " + (++protoPhases);
                        phase.AddTargets(protoGreerlings, log);
                    }
                    else
                    {
                        phase.Name = "Below 10% " + (++below10Phases);
                        AddMainTitansToPhase(phase, greer, greeAndReeg, ereg, log);
                    }

                    phases.Add(phase);
                    phase.OverrideEnd(Math.Min(phase.End, finalHPPhase.End));
                }
            }
        }
        return phases;
    }
    internal override List<PhaseData> GetPhases(ParsedEvtcLog log, bool requirePhases)
    {
        List<PhaseData> phases = GetInitialPhase(log);
        SingleActor greer = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.Greer)) ?? throw new MissingKeyActorsException("Greer not found");
        var greeAndReegIDs = new List<int>
        {
            (int) TargetID.Reeg,
            (int) TargetID.Gree,
        };
        var greeAndReeg = Targets.Where(x => x.IsAnySpecies(greeAndReegIDs));
        // Ereg is present in CM
        var ereg = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.Ereg));
        AddMainTitansToPhase(phases[0], greer, greeAndReeg, ereg, log);
        // The Proto-Greelings can respawn during 10%
        var protoGreerlings = Targets.Where(x => x.IsSpecies(TargetID.ProtoGreerling));
        phases[0].AddTargets(protoGreerlings, log, PhaseData.TargetPriority.Blocking);
        phases.AddRange(ComputePhases(log, greer, greeAndReeg, ereg, protoGreerlings, (EncounterPhaseData)phases[0], requirePhases));
        return phases;
    }

    internal override void ComputeNPCCombatReplayActors(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputeNPCCombatReplayActors(target, log, replay);
        }

        (long start, long end) lifespan;

        switch (target.ID)
        {
            case (int)TargetID.Greer:
                AddSweepTheMoldRakeTheRot(target, log, replay);
                AddStompTheGrowth(target, log, replay);
                AddScatteringSporeblast(target, log, replay);
                AddEnfeeblingMiasma(target, log, replay);
                AddRainOfSpores(target, log, replay);
                AddRipplesOfRot(target, log, replay);
                AddBlobOfBlight(target, log, replay);
                AddCageOfDecayOrNoxiousBlight(target, log, replay);

                // Getting breakbar times to filter some effects of different sizes appearing at the end of it.
                var breakbars = target.GetBuffStatus(log, [DamageImmunity1, DamageImmunity2, DamageImmunity3]).Where(x => x.Value > 0);
                foreach (var breakbar in breakbars)
                {
                    // Rot the World - AoEs
                    if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerRotTheWorld, out var rotTheWorld))
                    {
                        foreach (EffectEvent effect in rotTheWorld.Where(x => x.Time >= breakbar.Start && x.Time <= breakbar.End))
                        {
                            lifespan = effect.ComputeLifespan(log, effect.Duration);
                            replay.Decorations.AddWithBorder(new CircleDecoration(240, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position)), Colors.LightOrange, 0.2);
                        }
                    }
                }

                // Rot the World - Breakbar
                replay.Decorations.AddActiveBreakbars(log, target);

                // Invulnerable Barrier
                if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerInvulnerableBarrier, out var invulnerableBarriers))
                {
                    foreach (EffectEvent effect in invulnerableBarriers)
                    {
                        lifespan = effect.ComputeLifespan(log, effect.Duration);
                        replay.Decorations.AddWithBorder(new CircleDecoration(600, lifespan, Colors.GreenishYellow, 0.2, new AgentConnector(target)), Colors.GreenishYellow, 0.4);
                    }
                }
                break;
            case (int)TargetID.Reeg:
                AddEmpoweringBlast(target, log, replay);
                AddScatteringSporeblast(target, log, replay);
                AddRainOfSpores(target, log, replay);
                AddBlobOfBlight(target, log, replay);
                AddCageOfDecayOrNoxiousBlight(target, log, replay);
                // During main boss phases Reeg can use Sweep the Mold but he will not use Rake the Rot and Stomp the Growth
                AddSweepTheMoldRakeTheRot(target, log, replay);
                break;
            case (int)TargetID.Gree:
                AddEmpoweringBlast(target, log, replay);
                AddSweepTheMoldRakeTheRot(target, log, replay);
                AddStompTheGrowth(target, log, replay);
                AddRipplesOfRot(target, log, replay);
                AddEnfeeblingMiasma(target, log, replay);
                AddCageOfDecayOrNoxiousBlight(target, log, replay);
                break;
            case (int)TargetID.Ereg:
                AddEmpoweringBlast(target, log, replay);
                AddScatteringSporeblast(target, log, replay);
                AddEnfeeblingMiasma(target, log, replay);
                AddRainOfSpores(target, log, replay);
                AddBlobOfBlight(target, log, replay);
                // Rare edge case, sometimes Ereg can cast these
                AddSweepTheMoldRakeTheRot(target, log, replay);
                AddStompTheGrowth(target, log, replay);
                break;
            case (int)TargetID.ProtoGreerling:
                AddSweepTheMoldRakeTheRot(target, log, replay);
                AddStompTheGrowth(target, log, replay);
                AddScatteringSporeblast(target, log, replay);
                break;
            case (int)TargetID.EmpoweringBeast:
                AddEmpoweringBlast(target, log, replay);
                // Blighting Stab - Indicator
                if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerBlightingStabIndicator, out var blightingStabIndicator))
                {
                    foreach (EffectEvent effect in blightingStabIndicator)
                    {
                        // Duration too long by 500ms, use damage effect as end time
                        lifespan = effect.ComputeLifespanWithSecondaryEffectAndPosition(log, EffectGUIDs.GreerBlightingStabDamage);
                        replay.Decorations.Add(new CircleDecoration(300, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position)));
                    }
                }

                // Blighting Stab - Damage
                if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerBlightingStabDamage, out var blightingStabDamage))
                {
                    foreach (EffectEvent effect in blightingStabDamage)
                    {
                        lifespan = effect.ComputeLifespan(log, 1000);
                        replay.Decorations.Add(new CircleDecoration(300, lifespan, Colors.GreenishYellow, 0.2, new PositionConnector(effect.Position)));
                    }
                }
                break;
            default:
                break;
        }
    }

    internal override void ComputePlayerCombatReplayActors(PlayerActor player, ParsedEvtcLog log, CombatReplay replay)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputePlayerCombatReplayActors(player, log, replay);
        }

        // Eruption of Rot - Green AoE
        if (log.CombatData.TryGetEffectEventsByDstWithGUIDs(player.AgentItem,
            [EffectGUIDs.GreerEruptionOfRotGreen, EffectGUIDs.GreerEruptionOfRotGreen2, EffectGUIDs.GreerEruptionofRotGreen3],
            out var noxiousBlight))
        {
            foreach (EffectEvent effect in noxiousBlight)
            {
                long duration = effect.GUIDEvent.GUID == EffectGUIDs.GreerEruptionOfRotGreen ? 10000 : 8000;
                string icon =
                    effect.GUIDEvent.GUID == EffectGUIDs.GreerEruptionOfRotGreen
                    || effect.GUIDEvent.GUID == EffectGUIDs.GreerEruptionOfRotGreen2
                    ? ParserIcons.GreenMarkerSize2Overhead : ParserIcons.GreenMarkerSize3Overhead;
                long growing = effect.Time + duration;
                (long start, long end) lifespan = effect.ComputeLifespan(log, duration);
                var circle = new CircleDecoration(240, lifespan, Colors.DarkGreen, 0.2, new AgentConnector(player));
                replay.Decorations.AddWithGrowing(circle, growing, true);
                replay.Decorations.AddOverheadIcon(lifespan, player, icon);
            }
        }

        // Infectious Rot - Failed Green AoE | Plague Rot - Failed Green AoE CM
        var infectiousRot = player.GetBuffStatus(log, [InfectiousRotBuff, PlagueRot]).Where(x => x.Value > 0);
        foreach (var segment in infectiousRot)
        {
            replay.Decorations.Add(new CircleDecoration(200, segment.TimeSpan, Colors.Red, 0.2, new AgentConnector(player)));
        }

    }

    internal override void ComputeEnvironmentCombatReplayDecorations(ParsedEvtcLog log, CombatReplayDecorationContainer environmentDecorations)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputeEnvironmentCombatReplayDecorations(log, environmentDecorations);
        }

        // Wave of Corruption
        if (log.CombatData.TryGetEffectEventsByGUID(EffectGUIDs.GreerWaveOfCorruption1, out var shockwaves))
        {
            foreach (EffectEvent effect in shockwaves)
            {
                (long start, long end) lifespan = (effect.Time, effect.Time + 3000);
                environmentDecorations.AddShockwave(new PositionConnector(effect.Position), lifespan, Colors.Purple, 0.2, 1500);
            }
        }
    }

    private static void AddScatteringSporeblast(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        // Scattering Sporeblast - Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerScatteringSporeblastIndicator, out var sporeblasts))
        {
            foreach (EffectEvent effect in sporeblasts)
            {
                (long start, long end) lifespan = effect.ComputeLifespan(log, effect.Duration);
                var indicator = new CircleDecoration(100, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position));
                replay.Decorations.Add(indicator);
            }
        }
    }

    private static void AddSweepTheMoldRakeTheRot(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        // Swepp the Mold / Rake the Rot - Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerSweepTheMoldRakeTheRotIndicator, out var indicators))
        {
            var casts = target.GetAnimatedCastEvents(log).Where(x =>
            x.SkillID == SweepTheMold || x.SkillID == SweepTheMold2 || x.SkillID == SweepTheMold3 ||
            x.SkillID == RakeTheRot || x.SkillID == RakeTheRot2 || x.SkillID == RakeTheRot3);

            foreach (var cast in casts)
            {
                foreach (EffectEvent effect in indicators.Where(x => x.Time >= cast.Time && x.Time < cast.Time + 1000)) // 1 second padding
                {
                    // Sweep the Mold has a X 20 and Y 40 offset, the X is already covered by the effect rotation.
                    // Adding 40 to the radius matches the in game visual
                    uint radius = 0;
                    switch (cast.SkillID)
                    {
                        case SweepTheMold:
                            radius = 750 + 40;
                            break;
                        case RakeTheRot:
                            radius = 750;
                            break;
                        case SweepTheMold2:
                            radius = 950 + 40;
                            break;
                        case RakeTheRot2:
                            radius = 950;
                            break;
                        case SweepTheMold3:
                            radius = 550 + 40;
                            break;
                        case RakeTheRot3:
                            radius = 550;
                            break;
                        default:
                            break;
                    }

                    (long start, long end) lifespan = effect.ComputeLifespan(log, effect.Duration);
                    var cone = new PieDecoration(radius, 120, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z + 90));
                    replay.Decorations.Add(cone);
                }
            }
        }
    }

    private static void AddEnfeeblingMiasma(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        (long start, long end) lifespan;

        // Enfeebling Miasma - Cone Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerEnfeeblingMiasma, out var miasmaIndicator))
        {
            foreach (EffectEvent effect in miasmaIndicator)
            {
                lifespan = effect.ComputeLifespan(log, 6000);
                var cone = new PieDecoration(2000, 60, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z + 90));
                replay.Decorations.Add(cone);
            }
        }

        // Enfeebling Miasma - Gas Circles
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerEnfeeblingMiasmaGasMoving, out var miasmaAnimation) &&
            log.CombatData.TryGetEffectEventsBySrcWithGUIDs(target.AgentItem, [EffectGUIDs.GreerEnfeeblingMiasmaGasClouds, EffectGUIDs.GreerEnfeeblingMiasmaGasCloudsNew], out var miasmaClouds))
        {
            foreach (EffectEvent animation in miasmaAnimation)
            {
                foreach (EffectEvent cloud in miasmaClouds.Where(x => x.Time > animation.Time && x.Time < animation.Time + 6000))
                {
                    long duration = cloud.GUIDEvent.GUID == EffectGUIDs.GreerEnfeeblingMiasmaGasClouds ? 12000 : 13000;
                    lifespan = cloud.ComputeLifespan(log, duration);
                    var circle = new CircleDecoration(150, lifespan, Colors.Purple, 0.2, new PositionConnector(cloud.Position));
                    replay.Decorations.AddWithBorder(circle, Colors.Red, 0.2);
                    if (!log.CombatData.HasMissileData)
                    {
                        replay.Decorations.AddProjectile(animation.Position, cloud.Position, (animation.Time, cloud.Time), Colors.Purple, 0.2, 150);
                    }
                }
            }
        }

        // Enfeebling Miasma - Gas Projectiles
        var enfeeblingMiasmaCloud = log.CombatData.GetMissileEventsBySkillIDs([EnfeeblingMiasma, EnfeeblingMiasma2, EnfeeblingMiasma3, EnfeeblingMiasma4]).Where(x => x.Src.Is(target.AgentItem));
        replay.Decorations.AddNonHomingMissiles(log, enfeeblingMiasmaCloud, Colors.Purple, 0.2, 150);
    }

    private static void AddCageOfDecayOrNoxiousBlight(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        (long start, long end) lifespan;

        // Cage of Decay - Arrow Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerCageOfDecayArrowIndicator, out var cageOfDecayArrows))
        {
            foreach (EffectEvent effect in cageOfDecayArrows)
            {
                lifespan = effect.ComputeLifespan(log, 5000);
                var offset = new Vector3(700, 0, 0);
                var arrow = new RectangleDecoration(1400, 100, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position).WithOffset(offset, true)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z - 90));
                replay.Decorations.Add(arrow);
            }
        }

        // Cage of Decay - Circle Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerCageOfDecayCircleIndicator, out var cageOfDecayCirclesIndicators))
        {
            foreach (EffectEvent effect in cageOfDecayCirclesIndicators)
            {
                long duration = 5000;
                long growing = effect.Time + duration;
                lifespan = effect.ComputeLifespan(log, duration);
                var circle = new CircleDecoration(360, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position));
                replay.Decorations.AddWithGrowing(circle, growing);
            }
        }

        // Cage of Decay + Noxious Blight - Roots
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerCageOfDecayRoots, out var cageOfDecayRoots))
        {
            foreach (EffectEvent effect in cageOfDecayRoots)
            {
                lifespan = effect.ComputeLifespan(log, 2000);
                var roots = (RectangleDecoration)new RectangleDecoration(50, 150, lifespan, Colors.GreenishYellow, 0.3, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z));
                replay.Decorations.AddWithBorder(roots, Colors.Purple, 0.2);
            }
        }

        // Cage of Decay + Noxious Blight - Circle Damage
        if (log.CombatData.TryGetEffectEventsBySrcWithGUIDs(target.AgentItem, [EffectGUIDs.GreerCageOfDecayCircleDamage, EffectGUIDs.GreerCageOfDecayCircleDamageNew], out var cageOfDecayCirclesDamage))
        {
            foreach (EffectEvent effect in cageOfDecayCirclesDamage)
            {
                // Durations: Cage of Decay - 23000 | Eruption of Rot - 8000
                lifespan = effect.ComputeLifespan(log, effect.Duration);
                var circle = new CircleDecoration(360, lifespan, Colors.LightPurple, 0.3, new PositionConnector(effect.Position));
                replay.Decorations.AddWithBorder(circle, Colors.GreenishYellow, 0.3);
            }
        }

        // Cage of Decay - Moving roots walls
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerCageOfDecayMovingWalls, out var cageOfDecayWalls))
        {
            foreach (EffectEvent effect in cageOfDecayWalls)
            {
                lifespan = effect.ComputeLifespan(log, 2000);
                var wall = (RectangleDecoration)new RectangleDecoration(200, 50, lifespan, Colors.GreenishYellow, 0.3, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z));
                replay.Decorations.AddWithBorder(wall, Colors.Purple, 0.2);
            }
        }

        // Cage of Decay - Roots walls around the circle of damage
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerCageOfDecayCircleWalls, out var cageOfDecayCircleWalls))
        {
            foreach (EffectEvent effect in cageOfDecayCircleWalls)
            {
                lifespan = effect.ComputeLifespan(log, 23000);
                var wall = (RectangleDecoration)new RectangleDecoration(200, 100, lifespan, Colors.GreenishYellow, 0.3, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z));
                replay.Decorations.AddWithBorder(wall, Colors.Purple, 0.2);
            }
        }
    }

    private static void AddRainOfSpores(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        // Rain of Spores - Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerRainOfSporesIndicator, out var rainOfSpores))
        {
            foreach (EffectEvent effect in rainOfSpores)
            {
                (long start, long end) lifespan = effect.ComputeLifespan(log, effect.Duration);
                replay.Decorations.Add(new CircleDecoration(200, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position)));
            }
        }
    }

    private static void AddStompTheGrowth(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        // Stomp the Growth - Circle indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerStompTheGrowth, out var stompTheGrowth))
        {
            var casts = target.GetAnimatedCastEvents(log).Where(x => x.SkillID == StompTheGrowth || x.SkillID == StompTheGrowth2 || x.SkillID == StompTheGrowth3);

            foreach (var cast in casts)
            {
                foreach (EffectEvent effect in stompTheGrowth.Where(x => x.Time >= cast.Time && x.Time < cast.Time + 3000)) // 3 seconds padding
                {
                    uint radius = 0;
                    switch (cast.SkillID)
                    {
                        case StompTheGrowth:
                            radius = 800;
                            break;
                        case StompTheGrowth2:
                            radius = 600;
                            break;
                        case StompTheGrowth3:
                            radius = 1000;
                            break;
                        default:
                            break;
                    }
                    (long start, long end) lifespan = effect.ComputeLifespan(log, effect.Duration);
                    var circle = new CircleDecoration(radius, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position));
                    replay.Decorations.AddWithGrowing(circle, effect.Time + effect.Duration);
                }
            }
        }
    }

    private static void AddRipplesOfRot(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        (long start, long end) lifespan;

        // Ripples of Rot - Inner Circle
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerRipplesOfRotIndicator1, out var ripplesOfRotIndicator1))
        {
            foreach (EffectEvent effect in ripplesOfRotIndicator1)
            {
                lifespan = effect.ComputeLifespan(log, effect.Duration);
                var innerCircle = new CircleDecoration(240, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position));
                replay.Decorations.AddWithGrowing(innerCircle, effect.Time + effect.Duration);
            }
        }

        // Ripples of Rot - Outer Circle
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerRipplesOfRotIndicator2, out var ripplesOfRotIndicator2))
        {
            foreach (EffectEvent effect in ripplesOfRotIndicator2)
            {
                lifespan = effect.ComputeLifespan(log, effect.Duration);
                var outerCircle = new CircleDecoration(800, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position));
                replay.Decorations.AddWithBorder(outerCircle, Colors.LightOrange, 0.2);
            }
        }

        // Ripples of Rot - Moving roots walls
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerRipplesOfRotMovingWalls, out var movingWalls))
        {
            foreach (EffectEvent effect in movingWalls)
            {
                lifespan = effect.ComputeLifespan(log, 2000);
                var wall = (RectangleDecoration)new RectangleDecoration(100, 50, lifespan, Colors.GreenishYellow, 0.3, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z));
                replay.Decorations.AddWithBorder(wall, Colors.Purple, 0.2);
            }
        }

        // Ripples of Rot - Roots Walls
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerRipplesOfRotWalls, out var walls))
        {
            foreach (EffectEvent effect in walls)
            {
                lifespan = effect.ComputeLifespan(log, 23000);
                var wall = (RectangleDecoration)new RectangleDecoration(200, 100, lifespan, Colors.GreenishYellow, 0.3, new PositionConnector(effect.Position)).UsingRotationConnector(new AngleConnector(effect.Rotation.Z));
                replay.Decorations.AddWithBorder(wall, Colors.Purple, 0.2);
            }
        }
    }

    private static void AddBlobOfBlight(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        (long start, long end) lifespan;

        // Blob of Blight - AoE Indicator
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerBlobOfBlightIndicator, out var blobOfBlightIndicator))
        {
            foreach (EffectEvent effect in blobOfBlightIndicator)
            {
                // The effect has 0 duration logged
                lifespan = effect.ComputeLifespan(log, 2315);
                replay.Decorations.AddWithGrowing(new CircleDecoration(300, lifespan, Colors.LightOrange, 0.2, new PositionConnector(effect.Position)), lifespan.end);
            }
        }

        // Blob of Blight - Stationary Orb
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(target.AgentItem, EffectGUIDs.GreerBlobofBlightStationary, out var blobOfBlight))
        {
            foreach (EffectEvent effect in blobOfBlight)
            {
                lifespan = effect.ComputeLifespan(log, 7000);
                replay.Decorations.Add(new CircleDecoration(60, lifespan, Colors.GreenishYellow, 0.3, new PositionConnector(effect.Position)));
                replay.Decorations.Add(new DoughnutDecoration(60, 80, lifespan, Colors.LightPurple, 0.3, new PositionConnector(effect.Position)));
            }
        }

        // Blob of Blight - Moving Orbs
        // Using the projectile velocity to distinguish between the main orbs and the mini orbs
        // Main orbs have 0.3 and mini orbs have 0.5, once the main orb hits a player, the mini orbs have 0.4
        var blobOfBlightOrbs = log.CombatData.GetMissileEventsBySrcBySkillIDs(target.AgentItem, [BlobOfBlight, BlobOfBlight2, BlobOfBlight3]);
        var blobOfBlightMainOrbs = blobOfBlightOrbs.Where(x => x.LaunchEvents.Any(x => x.Speed == 0.3f));
        var blobOfBlightMiniOrbs = blobOfBlightOrbs.Where(x => x.LaunchEvents.Any(x => x.Speed == 0.4f || x.Speed == 0.5f));

        // Main Orbs
        CombatReplayDecorationContainer.AddHomingMissiles(log, blobOfBlightMainOrbs, (launch, lifespan, connector) =>
        {
            replay.Decorations.Add(new CircleDecoration(60, lifespan, Colors.GreenishYellow, 0.3, connector));
            replay.Decorations.Add(new DoughnutDecoration(60, 80, lifespan, Colors.LightPurple, 0.3, connector));
        });

        // Mini Orbs
        replay.Decorations.AddNonHomingMissiles(log, blobOfBlightMiniOrbs, Colors.GreenishYellow, 0.3, 25);
    }

    private static void AddEmpoweringBlast(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        // Empowering Blast - Orbs
        var orbs = log.CombatData.GetMissileEventsBySrcBySkillIDs(target.AgentItem, [EmpoweringBlast1, EmpoweringBlast2]);
        replay.Decorations.AddHomingMissiles(log, orbs, Colors.Purple, 0.5, 25);
    }

    internal override void SetInstanceBuffs(ParsedEvtcLog log, List<InstanceBuff> instanceBuffs)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.SetInstanceBuffs(log, instanceBuffs);
        }

        var encounterPhases = log.LogData.GetEncounterPhases(log, LogID);
        foreach (var encounterPhase in encounterPhases)
        {
            if (encounterPhase.Success && encounterPhase.IsCM)
            {
                // The buff elegibility remains on players even if Ereg is dead
                var ereg = encounterPhase.Targets.Keys.FirstOrDefault(x => x.IsSpecies(TargetID.Ereg));
                if (ereg != null && log.CombatData.GetDeadEvents(ereg.AgentItem).Count == 0)
                {
                    instanceBuffs.Add(new(log.Buffs.BuffsByIDs[AchievementEligibilitySpareTheEreg], 1, encounterPhase));
                }

            }
        }
    }

    internal override void ComputeAchievementEligibilityEvents(ParsedEvtcLog log, Player p, List<AchievementEligibilityEvent> achievementEligibilityEvents)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputeAchievementEligibilityEvents(log, p, achievementEligibilityEvents);
        }
        {
            var unplaguedEligibilityEvents = new List<AchievementEligibilityEvent>();
            var greerPhases = log.LogData.GetEncounterPhases(log, LogID).Where(x => x.IsCM && x.IntersectsWindow(p.FirstAware, p.LastAware)).ToHashSet();
            var buffData = log.CombatData.GetBuffApplyDataByIDByDst(PlagueRot, p.AgentItem);
            foreach (var evt in buffData)
            {
                InsertAchievementEligibityEventAndRemovePhase(greerPhases, unplaguedEligibilityEvents, evt.Time, Ach_Unplagued, p);
            }
            AddSuccessBasedAchievementEligibityEvents(greerPhases, unplaguedEligibilityEvents, Ach_Unplagued, p);
            achievementEligibilityEvents.AddRange(unplaguedEligibilityEvents);
        }
    }
}
