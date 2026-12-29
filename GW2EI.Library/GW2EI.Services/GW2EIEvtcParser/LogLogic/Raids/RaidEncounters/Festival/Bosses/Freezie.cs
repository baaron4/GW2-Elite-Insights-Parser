using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.Exceptions;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using GW2EIEvtcParser.ParserHelpers;
using static GW2EIEvtcParser.ArcDPSEnums;
using static GW2EIEvtcParser.EIData.Mechanic.MechanicSeverity;
using static GW2EIEvtcParser.LogLogic.LogLogicPhaseUtils;
using static GW2EIEvtcParser.LogLogic.LogLogicUtils;
using static GW2EIEvtcParser.MechanicIDs;
using static GW2EIEvtcParser.ParserHelpers.LogImages;
using static GW2EIEvtcParser.SkillIDs;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.LogLogic;

internal class Freezie : FestivalRaidEncounterLogic
{
    public Freezie(int triggerID) : base(triggerID)
    {
        MechanicList.Add(new MechanicGroup([
            new MechanicGroup([
                new PlayerDstBuffApplyMechanic(AuroraBeamTargetBuff, Mech_AuroraBeamTarget, new (Symbols.Star, Colors.Purple), new ("AuroraBeam.T", "Targeted by Aurora Beam", "Aurora Beam Target"), Sev1),
                new PlayerDstHealthDamageHitMechanic([AuroraBeam1, AuroraBeam2, AuroraBeam3], Mech_AuroraBeam, new (Symbols.StarDiamond, Colors.Purple), new ("AuroraBeam.H", "Hit by Aurora Beam", "Aurora Beam Hit"), Sev0),
                new EnemyCastStartMechanic([AuroraBeam1, AuroraBeam2, AuroraBeam3], Mech_AuroraBeamCast, new (Symbols.StarDiamondOpen, Colors.Purple), new ("AuroraBeam.C", "Casted Aurora Beam", "Aurora Beam Cast"), Sev3),
            ]),
            new MechanicGroup([
                new PlayerDstBuffApplyMechanic(GiantSnowballFreezieTargetBuff1, Mech_GiantSnowballTarget, new (Symbols.Star, Colors.Purple, 5), new ("GiantSnowball.T", "Targeted by Giant Snowball", "Giant Snowball Target"), Sev1),
                new PlayerDstHealthDamageHitMechanic(GiantSnowballFreezieDamage, Mech_GiantSnowball, new (Symbols.Circle, Colors.White), new ("GiantSnowball.H", "Hit by Giant Snowball", "Giant Snowball Hit"), Sev0),
                new EnemyCastStartMechanic(GiantSnowballFreezieCast, Mech_GiantSnowballCast, new (Symbols.CircleOpen, Colors.White), new ("GiantSnowball.C", "Casted Giant Snowball", "Giant Snowball Cast"), Sev3),
            ]),
            new PlayerDstHealthDamageHitMechanic(Blizzard, Mech_Blizzard, new (Symbols.CircleOpen, Colors.Orange), new ("Blizzard.H", "Hit by Blizzard (Outer circle)", "Blizzard Hit"), Sev1),
            new MechanicGroup([
                new PlayerDstHealthDamageHitMechanic(FrostPatchDamage, Mech_FrostPatch, new (Symbols.Octagon, Colors.Blue), new ("FrostPatch.H", "Hit by Frost Patch (Cracks)", "Frost Patch Hit (Cracks)"), Sev1),
                new EnemyCastStartMechanic(FrostPatchSkill, Mech_FrostPatchCast, new (Symbols.Octagon, Colors.LightBlue), new ("FrostPatch.C", "Casted Frost Patch", "Frost Patch Cast"), Sev3),
            ]),
            new PlayerDstHealthDamageHitMechanic([JuttingIceSpikes1, JuttingIceSpikes2], Mech_JuttingIceSpikes, new (Symbols.TriangleDown, Colors.LightGrey), new ("IceSpike.H", "Hit by Jutting Ice Spike", "Jutting Ice Spike Hit"), Sev2),
            new PlayerCastStartMechanic(FireSnowball, Mech_FireSnowball, new (Symbols.TriangleUp, Colors.White), new ("Snowball.C", "Used SAK: Throw Snowball", "Threw Snowball"), Sev2),
            new EnemyDstBuffApplyMechanic(IcyBarrier, Mech_IcyBarrier, new (Symbols.Square, Colors.DarkBlue), new ("IcyBarrier.A", "Icy Barrier Applied", "Icy Barrier Application"), Sev1),
        ])
        );
        Extension = "freezie";
        Icon = EncounterIconFreezie;
        LogID |= 0x000001;
    }

    internal override CombatReplayMap GetCombatMapInternal(ParsedEvtcLog log, CombatReplayDecorationContainer arenaDecorations, CombatReplayMap? parentMap = null)
    {
        var crMap = new CombatReplayMap(
                        (510, 574),
                        (-5640, 7548.3, -3332, 10151.6)); // This may need some minor adjustements
        AddArenaDecorationsPerEncounter(log, arenaDecorations, LogID, CombatReplayFreezie, crMap, parentMap);
        return crMap;
    }

    internal override List<InstantCastFinder> GetInstantCastFinders()
    {
        return
        [
            new DamageCastFinder(ColdHeartedAura, ColdHeartedAura),
        ];
    }

    internal override void EIEvtcParse(ulong gw2Build, EvtcVersionEvent evtcVersion, LogData logData, AgentData agentData, List<CombatItem> combatData, IReadOnlyDictionary<uint, ExtensionHandler> extensions)
    {
        // Snow Piles
        var snowPiles = combatData.Where(x => MaxHealthUpdateEvent.GetMaxHealth(x) <= 1 && x.IsStateChange == StateChange.MaxHealthUpdate).Select(x => agentData.GetAgent(x.SrcAgent, x.Time)).Where(x => x.Type == AgentItem.AgentType.VolatileSpecies && x.HitboxWidth == 2 && x.HitboxHeight == 300);
        foreach (AgentItem pile in snowPiles)
        {
            pile.OverrideID(TargetID.SnowPile, agentData);
        }
        base.EIEvtcParse(gw2Build, evtcVersion, logData, agentData, combatData, extensions);
    }

    internal override List<PhaseData> GetPhases(ParsedEvtcLog log, bool requirePhases)
    {
        List<PhaseData> phases = GetInitialPhase(log);
        SingleActor? mainTarget = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.Freezie));
        SingleActor? heartTarget = Targets.FirstOrDefault(x => x.IsSpecies(TargetID.FreeziesFrozenHeart));
        if (mainTarget == null)
        {
            throw new MissingKeyActorsException("Freezie not found");
        }
        phases[0].AddTarget(mainTarget, log);
        if (!requirePhases)
        {
            return phases;
        }
        phases.AddRange(GetSubPhasesByInvul(log, Determined895, mainTarget, true, true));
        for (int i = 1; i < phases.Count; i++)
        {
            PhaseData phase = phases[i];
            phase.AddParentPhase(phases[0]);
            if (i % 2 == 1)
            {
                phase.Name = "Phase " + (i + 1) / 2;
                phase.AddTarget(mainTarget, log);
            }
            else
            {
                phase.Name = "Heal " + (i) / 2;
                phase.AddTarget(heartTarget, log);
            }
        }
        return phases;
    }

    internal override void CheckSuccess(CombatData combatData, AgentData agentData, LogData logData, IReadOnlyCollection<AgentItem> playerAgents, LogData.LogSuccessHandler successHandler)
    {
        RewardEvent? reward = combatData.GetRewardEvents().FirstOrDefault(x => x.RewardType == RewardTypes.OldRaidReward1 && x.Time > logData.LogStart);
        if (reward != null)
        {
            successHandler.SetSuccess(true, reward.Time);
        }
        else
        {
            AgentItem freezie = agentData.GetStableSpeciesByID(TargetID.Freezie).FirstOrDefault() ?? throw new MissingKeyActorsException("Freezie not found");
            successHandler.SetSuccess(false, freezie.LastAware);
        }
    }

    internal override LogData.StartStatus GetLogStartStatus(CombatData combatData, AgentData agentData, LogData logData)
    {
        AgentItem freezie = agentData.GetStableSpeciesByID(TargetID.Freezie).FirstOrDefault() ?? throw new MissingKeyActorsException("Freezie not found");
        HealthUpdateEvent? freezieHpUpdate = combatData.GetHealthUpdateEvents(freezie).FirstOrDefault(x => x.Time >= freezie.FirstAware);
        if ((freezieHpUpdate != null && freezieHpUpdate.HealthPercent <= 90))
        {
            return LogData.StartStatus.Late;
        }
        AgentItem? heart = agentData.GetStableSpeciesByID(TargetID.FreeziesFrozenHeart).FirstOrDefault();
        if (heart != null)
        {
            HealthUpdateEvent? heartHpUpdate = combatData.GetHealthUpdateEvents(heart).FirstOrDefault(x => x.Time >= freezie.FirstAware);
            if ((heartHpUpdate != null && heartHpUpdate.HealthPercent > 0))
            {
                return LogData.StartStatus.Late;
            }
        }
        return LogData.StartStatus.Normal;
    }

    internal override IReadOnlyList<TargetID> GetTargetsIDs()
    {
        return
        [
            TargetID.Freezie,
            TargetID.FreeziesFrozenHeart
        ];
    }

    internal override IReadOnlyList<TargetID> GetTrashMobsIDs()
    {
        return
        [
            TargetID.IceStormer,
            TargetID.IceSpiker,
            TargetID.IcyProtector,
            TargetID.SnowPile,
        ];
    }

    internal override void ComputeNPCCombatReplayActors(NPC target, ParsedEvtcLog log, CombatReplay replay)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputeNPCCombatReplayActors(target, log, replay);
        }
        switch (target.ID)
        {
            case (int)TargetID.Freezie:
                // Fixation tether to Icy Protector
                var fixations = GetBuffApplyRemoveSequence(log.CombatData, IcyBarrier, target, true, true);
                replay.Decorations.AddTethers(fixations, "rgba(30, 144, 255, 0.4)");
                break;
            default:
                break;
        }
    }

    internal override void ComputePlayerCombatReplayActors(PlayerActor p, ParsedEvtcLog log, CombatReplay replay)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputePlayerCombatReplayActors(p, log, replay);
        }

        // Fixation Aurora Beam
        var fixatedBeam = p.GetBuffStatus(log, AuroraBeamTargetBuff).Where(x => x.Value > 0);
        replay.Decorations.AddOverheadIcons(fixatedBeam, p, ParserIcons.FixationPurpleOverhead);

        // Fixation Giant Snowball
        var fixated = p.GetBuffStatus(log, GiantSnowballFreezieTargetBuff1).Where(x => x.Value > 0);
        replay.Decorations.AddOverheadIcons(fixated, p, ParserIcons.FixationYellowOverhead);
    }

    internal override void ComputeEnvironmentCombatReplayDecorations(ParsedEvtcLog log, CombatReplayDecorationContainer environmentDecorations)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputeEnvironmentCombatReplayDecorations(log, environmentDecorations);
        }

        (long start, long end) lifespan;

        // Frost Patch
        if (log.CombatData.TryGetEffectEventsByGUID(EffectGUIDs.FreezieFrozenPatch, out var frozenPatches))
        {
            foreach (EffectEvent effect in frozenPatches)
            {
                lifespan = effect.ComputeLifespan(log, 30000);
                var connector = new PositionConnector(effect.Position);
                var rotationConnector = new AngleConnector(effect.Rotation.Z);
                environmentDecorations.Add(new RectangleDecoration(50, 190, lifespan, Colors.White, 0.4, connector).UsingRotationConnector(rotationConnector));
            }
        }

        // This effect is the orange AoE spawned by the Giant Snowball and the AoEs during the healing phase and last phase
        // The effect for the snowball last 1000, the others 2700
        if (log.CombatData.TryGetEffectEventsByGUID(EffectGUIDs.FreezieOrangeAoE120, out var orangeAoEs))
        {
            foreach (EffectEvent effect in orangeAoEs)
            {
                lifespan = (effect.Time, effect.Time + effect.Duration);
                var connector = new PositionConnector(effect.Position);
                var circle = new CircleDecoration(120, lifespan, Colors.LightOrange, 0.2, connector);
                environmentDecorations.AddWithGrowing(circle, lifespan.end);
            }
        }

        // Blizzard Ring
        if (log.CombatData.TryGetEffectEventsByGUID(EffectGUIDs.FreezieDoughnutRing, out var blizzards))
        {
            foreach (EffectEvent effect in blizzards)
            {
                lifespan = effect.ComputeLifespan(log, 10000);
                var connector = new PositionConnector(effect.Position);
                environmentDecorations.Add(new DoughnutDecoration(760, 1000, lifespan, Colors.Orange, 0.2, connector));
                // Thicker Borders
                environmentDecorations.Add(new DoughnutDecoration(760, 780, lifespan, Colors.Orange, 0.2, connector));
                environmentDecorations.Add(new DoughnutDecoration(980, 1000, lifespan, Colors.Orange, 0.2, connector));
            }
        }
    }

    internal override void SetInstanceBuffs(ParsedEvtcLog log, List<InstanceBuff> instanceBuffs)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.SetInstanceBuffs(log, instanceBuffs);
        }
    }

    internal override void ComputeAchievementEligibilityEvents(ParsedEvtcLog log, Player p, List<AchievementEligibilityEvent> achievementEligibilityEvents)
    {
        if (!log.LogData.IgnoreBaseCallsForCRAndInstanceBuffs)
        {
            base.ComputeAchievementEligibilityEvents(log, p, achievementEligibilityEvents);
        }
    }
}
