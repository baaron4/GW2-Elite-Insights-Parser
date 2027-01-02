using GW2EIEvtcParser.ParsedData;
using GW2EIEvtcParser.ParserHelpers;
using static GW2EIEvtcParser.ArcDPSEnums;
using static GW2EIEvtcParser.DamageModifierIDs;
using static GW2EIEvtcParser.EIData.Buff;
using static GW2EIEvtcParser.EIData.DamageModifiersUtils;
using static GW2EIEvtcParser.EIData.ProfHelper;
using static GW2EIEvtcParser.EIData.SkillModeDescriptor;
using static GW2EIEvtcParser.ParserHelper;
using static GW2EIEvtcParser.SkillIDs;
using static GW2EIEvtcParser.SpeciesIDs;

namespace GW2EIEvtcParser.EIData;

internal static class ThiefHelper
{
    internal static readonly List<InstantCastFinder> InstantCastFinder =
    [
        new BuffGainCastFinder(Shadowstep, Infiltration),
        new BuffLossCastFinder(ShadowReturn, Infiltration)
            .UsingChecker((evt, combatData, agentData, skillData) => evt.RemovedDuration > ServerDelayConstant),
        new DamageCastFinder(Mug, Mug),
        new DamageCastFinder(InfiltratorsStrike, InfiltratorsStrike),
        new BuffGainCastFinder(AssassinsSignet, AssassinsSignetActive),
        new BuffGiveCastFinder(DevourerVenomSkill, DevourerVenomBuff),
        new BuffGiveCastFinder(IceDrakeVenomSkill, IceDrakeVenomBuff),
        new BuffGiveCastFinder(SkaleVenomSkill, SkaleVenomBuff),
        new BuffGiveCastFinder(SoulStoneVenomSkill,SoulStoneVenomBuff),
        new BuffGiveCastFinder(SpiderVenomSkill,SpiderVenomBuff).
            UsingChecker((evt, combatData, agentData, skillData) => !evt.To.Is(evt.By) || Math.Abs(evt.AppliedDuration - 24000) < ServerDelayConstant)
            .UsingNotAccurate(), // same id as leeching venom trait?
        new EffectCastFinder(Pitfall, EffectGUIDs.ThiefPitfall2)
            .UsingSrcBaseSpecChecker(Spec.Thief),
        new EffectCastFinder(ThousandNeedles, EffectGUIDs.EnemyAoE240)
            .UsingSecondaryEffectSameSrcChecker(EffectGUIDs.ThiefThousandNeedles1, 280, 20)
            .UsingSecondaryEffectSameSrcChecker(EffectGUIDs.ThiefThousandNeedles2, 280, 20)
            .UsingSrcBaseSpecChecker(Spec.Thief),
        new EffectCastFinder(SealArea, EffectGUIDs.ThiefSealArea)
            .UsingSrcBaseSpecChecker(Spec.Thief),
        new BuffGainCastFinder(ShadowPortal, ShadowPortalOpenedBuff),
        new EffectCastFinderByDst(InfiltratorsSignetSkill, EffectGUIDs.ThiefInfiltratorsSignet1)
            .UsingDstBaseSpecChecker(Spec.Thief)
            .UsingSecondaryEffectSameSrcChecker(EffectGUIDs.ThiefInfiltratorsSignet2),
        new EffectCastFinderByDst(SignetOfAgilitySkill, EffectGUIDs.ThiefSignetOfAgility)
            .UsingDstBaseSpecChecker(Spec.Thief),
        new EffectCastFinderByDst(SignetOfShadowsSkill, EffectGUIDs.ThiefSignetOfShadows)
            .UsingDstBaseSpecChecker(Spec.Thief),
    ];

    internal static readonly IReadOnlyList<DamageModifierDescriptor> OutgoingDamageModifiers =
    [
        // Deadly Arts
        // - Exposed Weakness
        new BuffOnFoeDamageModifier(Mod_ExposedWeakness, NumberOfConditions, "Exposed Weakness", "10% if condition on target", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Thief, ByPresence, TraitImages.ExposedWeakness, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.StartOfLife, GW2Builds.July2018Balance),
        new BuffOnFoeDamageModifier(Mod_ExposedWeakness, NumberOfConditions, "Exposed Weakness", "2% per condition on target", DamageSource.NoPets, 2.0, DamageType.Strike, DamageType.All, Source.Thief, ByStack, TraitImages.ExposedWeakness, DamageModifierMode.All)
            .WithBuilds(GW2Builds.July2018Balance, GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_ExposedWeakness, NumberOfConditions, "Exposed Weakness", "2% per condition on target", DamageSource.NoPets, 2.0, DamageType.Strike, DamageType.All, Source.Thief, ByStack, TraitImages.ExposedWeakness, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.June2025Balance, GW2Builds.November2026Balance),
        new BuffOnFoeDamageModifier(Mod_ExposedWeakness, NumberOfConditions, "Exposed Weakness", "3% per condition on target", DamageSource.NoPets, 3.0, DamageType.Strike, DamageType.All, Source.Thief, ByStack, TraitImages.ExposedWeakness, DamageModifierMode.sPvPWvW)
            .WithBuilds(GW2Builds.June2025Balance, GW2Builds.November2026Balance),
        new BuffOnFoeDamageModifier(Mod_ExposedWeakness, NumberOfConditions, "Exposed Weakness", "4% per condition on target (max 5)", DamageSource.NoPets, 4.0, DamageType.Strike, DamageType.All, Source.Thief, ByStack, TraitImages.ExposedWeakness, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.November2026Balance),
        new BuffOnFoeDamageModifier(Mod_ExposedWeakness, NumberOfConditions, "Exposed Weakness", "3% per condition on target (max 5)", DamageSource.NoPets, 3.0, DamageType.Strike, DamageType.All, Source.Thief, ByStack, TraitImages.ExposedWeakness, DamageModifierMode.sPvPWvW)
            .WithBuilds(GW2Builds.November2026Balance),
        // - Executioner
        new DamageLogDamageModifier(Mod_Executioner, "Executioner", "20% if target <50% HP", DamageSource.NoPets, 20.0, DamageType.Strike, DamageType.All, Source.Thief, TraitImages.Executioner, (x, log) => x.AgainstUnderFifty, DamageModifierMode.All),

        // Critical Strikes
        // - Twin Fangs
        new DamageLogDamageModifier(Mod_TwinFangs, "Twin Fangs","7% if hp >=90%", DamageSource.NoPets, 7.0, DamageType.Strike, DamageType.All, Source.Thief, TraitImages.FerociousStrikes, (x, log) => x.IsOverNinety && x.HasCrit, DamageModifierMode.All)
            .WithBuilds(GW2Builds.StartOfLife, GW2Builds.March2024BalanceAndCerusLegendary),
        new DamageLogDamageModifier(Mod_TwinFangs, "Twin Fangs","7% if hp >=50%", DamageSource.NoPets, 7.0, DamageType.Strike, DamageType.All, Source.Thief, TraitImages.FerociousStrikes, (x, log) => x.HasCrit && x.From.GetCurrentHealthPercent(log, x.Time) >= 50.0, DamageModifierMode.All)
            .WithBuilds(GW2Builds.March2024BalanceAndCerusLegendary)
            .UsingApproximate(),
        // - Ferocious Strikes
        new DamageLogDamageModifier(Mod_FerociousStrikes, "Ferocious Strikes", "10% on critical strikes if target >50%", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Thief, TraitImages.FerociousStrikes, (x, log) => !x.AgainstUnderFifty && x.HasCrit, DamageModifierMode.All),

        // Trickery
        // - Lead Attacks
        new BuffOnActorDamageModifier(Mod_LeadAttacks, LeadAttacks, "Lead Attacks", "1% (10s) per initiative spent", DamageSource.NoPets, 1.0, DamageType.StrikeAndCondition, DamageType.All, Source.Thief, ByStack, TraitImages.LeadAttacks, DamageModifierMode.All),
        // It's not always possible to detect the presence of pistol and the trait is additive with itself. Staff master is worse as we can't detect endurance at all

        // Acrobatics
        // - Fluid Strikes
        new BuffOnActorDamageModifier(Mod_FluidStrikes, FluidStrikes, "Fluid Strikes", "10%", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Thief, ByPresence, TraitImages.FluidStrikes, DamageModifierMode.All)
            .WithBuilds(GW2Builds.July2023BalanceAndSilentSurfCM),
        // - Opportune Opening
        new BuffOnFoeDamageModifier(Mod_OpportuneOpening, [Chilled, Crippled, Immobile, Fear, Taunt], "Opportune Opening", "5% on target with movement impairing conditions", DamageSource.NoPets, 5.0, DamageType.Strike, DamageType.All, Source.Thief, ByPresence, TraitImages.OpportuneOpening, DamageModifierMode.All)
            .WithBuilds(GW2Builds.November2026Balance),

        // Spear
        new BuffOnActorDamageModifier(Mod_DistractingThrow, DistractingThrowBuff, "Distracting Throw", "10%", DamageSource.NoPets, 10, DamageType.StrikeAndCondition, DamageType.All, Source.Thief, ByPresence, SkillImages.DistractingThrow, DamageModifierMode.PvE),
        new BuffOnActorDamageModifier(Mod_DistractingThrow, DistractingThrowBuff, "Distracting Throw", "5%", DamageSource.NoPets, 5, DamageType.StrikeAndCondition, DamageType.All, Source.Thief, ByPresence, SkillImages.DistractingThrow, DamageModifierMode.sPvPWvW),
    ];

    internal static readonly IReadOnlyList<DamageModifierDescriptor> IncomingDamageModifiers =
    [
        // Marauder's Resilience
        new DamageLogDamageModifier(Mod_MaraudersResilience, "Marauder's Resilience", "-10% from foes within 360 range", DamageSource.Incoming, -10.0, DamageType.Strike, DamageType.All, Source.Thief, TraitImages.MaraudersResilience, (x, log) => TargetOutsideRangeChecker(x, log, 360, true), DamageModifierMode.All)
            .UsingApproximate()
            .WithBuilds(GW2Builds.April2019Balance),
        //
        new BuffOnActorDamageModifier(Mod_ShadowRefuge, ShadowRefugeBuff, "Shadow Refuge", "-20%", DamageSource.Incoming, -20.0, DamageType.StrikeAndCondition, DamageType.All, Source.Thief, ByPresence, SkillImages.ShadowRefuge, DamageModifierMode.All)
            .UsingSpecSpecificShared()
            .WithBuilds(GW2Builds.July2026Balance),
    ];


    internal static readonly IReadOnlyList<Buff> Buffs =
    [
        // Skills
        new Buff("Shadow Portal (Prepared)", ShadowPortalPreparedBuff, Source.Thief, BuffClassification.Other, SkillImages.PrepareShadowPortal),
        new Buff("Shadow Portal (Open)", ShadowPortalOpenedBuff, Source.Thief, BuffStackType.Stacking, 25, BuffClassification.Other, SkillImages.ShadowPortal),
        new Buff("Kneeling", Kneeling, Source.Thief, BuffClassification.Other, SkillImages.Kneel)
            .WithBuilds(GW2Builds.June2023BalanceAndSOTOBetaAndSilentSurfNM),
        new Buff("Shadow Refuge", ShadowRefugeBuff, Source.Thief, BuffClassification.Defensive, SkillImages.ShadowRefuge),
        // Signets
        new Buff("Signet of Malice", SignetOfMalice, Source.Thief, BuffClassification.Other, SkillImages.SignetOfMalice),
        new Buff("Assassin's Signet (Passive)", AssassinsSignetPassive, Source.Thief, BuffClassification.Other, SkillImages.AssassinsSignet),
        new Buff("Assassin's Signet (Active)", AssassinsSignetActive, Source.Thief, BuffClassification.Other, SkillImages.AssassinsSignet),
        new Buff("Infiltrator's Signet", InfiltratorsSignetBuff, Source.Thief, BuffClassification.Other, SkillImages.InfiltratorsSignet),
        new Buff("Signet of Agility", SignetOfAgilityBuff, Source.Thief, BuffClassification.Other, SkillImages.SignetOfAgility),
        new Buff("Signet of Shadows", SignetOfShadowsBuff, Source.Thief, BuffClassification.Other, SkillImages.SignetOfShadows),
        // Venoms // src is always the user, makes generation data useless
        new Buff("Skelk Venom", SkelkVenom, Source.Thief, BuffStackType.StackingConditionalLoss, 5, BuffClassification.Defensive, SkillImages.SkelkVenom),
        new Buff("Ice Drake Venom", IceDrakeVenomBuff, Source.Thief, BuffStackType.StackingConditionalLoss, 4, BuffClassification.Support, SkillImages.IceDrakeVenom),
        new Buff("Devourer Venom", DevourerVenomBuff, Source.Thief, BuffStackType.StackingConditionalLoss, 2, BuffClassification.Support, SkillImages.DevourerVenom),
        new Buff("Skale Venom", SkaleVenomBuff, Source.Thief, BuffStackType.StackingConditionalLoss, 4, BuffClassification.Offensive, SkillImages.SkaleVenom),
        new Buff("Spider Venom", SpiderVenomBuff, Source.Thief, BuffStackType.StackingConditionalLoss, 6, BuffClassification.Offensive, SkillImages.SpiderVenom),
        new Buff("Soul Stone Venom", SoulStoneVenomBuff, Source.Thief, BuffStackType.Stacking, 25, BuffClassification.Offensive, SkillImages.SoulStoneVenom),
        new Buff("Basilisk Venom", BasiliskVenomBuff, Source.Thief, BuffStackType.StackingConditionalLoss, 2, BuffClassification.Support, SkillImages.BasiliskVenom),
        new Buff("Petrified 1", Petrified1, Source.Thief, BuffClassification.Debuff, BuffImages.Stun),
        new Buff("Petrified 2", Petrified2, Source.Thief, BuffClassification.Debuff, BuffImages.Stun),
        new Buff("Infiltration", Infiltration, Source.Thief, BuffClassification.Other, SkillImages.Shadowstep),
        // Transforms
        new Buff("Dagger Storm", DaggerStorm, Source.Thief, BuffClassification.Other, SkillImages.DaggerStorm),
        // Traits
        new Buff("Hidden Killer", HiddenKiller, Source.Thief, BuffClassification.Other, TraitImages.Hiddenkiller),
        new Buff("Lead Attacks", LeadAttacks, Source.Thief, BuffStackType.Stacking, 15, BuffClassification.Other, TraitImages.LeadAttacks),
        new Buff("Instant Reflexes", InstantReflexes, Source.Thief, BuffClassification.Other, TraitImages.InstantReflexes)
            .WithBuilds(GW2Builds.StartOfLife, GW2Builds.November2026Balance),
        new Buff("Fluid Strikes", FluidStrikes, Source.Thief, BuffClassification.Other, TraitImages.FluidStrikes)
            .WithBuilds(GW2Builds.July2023BalanceAndSilentSurfCM),
        new Buff("Twin Fangs", TwinFangsBuff, Source.Thief, BuffClassification.Other, TraitImages.FerociousStrikes),
        // Spear
        new Buff("Distracting Throw", DistractingThrowBuff, Source.Thief, BuffStackType.Queue, 9, BuffClassification.Other, SkillImages.DistractingThrow),
        new Buff("Shadow Veil", ShadowVeilBuff, Source.Thief, BuffClassification.Other, SkillImages.ShadowVeil),
        new Buff("Shadow Veil (Stacks)", ShadowVeilBuffStacks, Source.Thief, BuffStackType.StackingConditionalLoss, 25, BuffClassification.Other, SkillImages.ShadowVeil),
    ];

    private static readonly HashSet<int> ThieveGuilds =
    [
        (int)MinionID.ThiefUnknown1,
        (int)MinionID.ThiefUnknown2,
        (int)MinionID.ThiefDaggerHuman,
        (int)MinionID.ThiefDaggerAsura,
        (int)MinionID.ThiefDaggerCharr,
        (int)MinionID.ThiefDaggerNorn,
        (int)MinionID.ThiefDaggerSylvari,
        (int)MinionID.ThiefPistolHuman,
        (int)MinionID.ThiefPistolAsura,
        (int)MinionID.ThiefPistolCharr,
        (int)MinionID.ThiefPistolNorn,
        (int)MinionID.ThiefPistolSylvari,
        (int)MinionID.ThiefSwordHuman1,
        (int)MinionID.ThiefSwordHuman2,
        (int)MinionID.ThiefSwordAsura1,
        (int)MinionID.ThiefSwordAsura2,
        (int)MinionID.ThiefSwordCharr1,
        (int)MinionID.ThiefSwordCharr2,
        (int)MinionID.ThiefSwordNorn1,
        (int)MinionID.ThiefSwordNorn2,
        (int)MinionID.ThiefSwordSylvari1,
        (int)MinionID.ThiefSwordSylvari2,
    ];

    internal static bool IsKnownMinionID(int id)
    {
        return ThieveGuilds.Contains(id);
    }

    internal static bool IsThievesGuild(AgentItem agentItem)
    {
        if (agentItem.Type == AgentItem.AgentType.VolatileSpecies)
        {
            return false;
        }
        return ThieveGuilds.Contains(agentItem.ID) ||
            DeadeyeHelper.IsThievesGuild(agentItem) ||
            DaredevilHelper.IsThievesGuild(agentItem) ||
            SpecterHelper.IsThievesGuild(agentItem) ||
            AntiquaryHelper.IsThievesGuild(agentItem);
    }

    internal static void AdjustMinionName(AgentItem minion)
    {
        switch (minion.ID)
        {
            case (int)MinionID.ThiefDaggerHuman:
            case (int)MinionID.ThiefDaggerAsura:
            case (int)MinionID.ThiefDaggerCharr:
            case (int)MinionID.ThiefDaggerNorn:
            case (int)MinionID.ThiefDaggerSylvari:
                minion.OverrideName("Dagger " + minion.Name);
                break;
            case (int)MinionID.ThiefPistolHuman:
            case (int)MinionID.ThiefPistolAsura:
            case (int)MinionID.ThiefPistolCharr:
            case (int)MinionID.ThiefPistolNorn:
            case (int)MinionID.ThiefPistolSylvari:
                minion.OverrideName("Pistol " + minion.Name);
                break;
            case (int)MinionID.ThiefSwordHuman1:
            case (int)MinionID.ThiefSwordHuman2:
            case (int)MinionID.ThiefSwordAsura1:
            case (int)MinionID.ThiefSwordAsura2:
            case (int)MinionID.ThiefSwordCharr1:
            case (int)MinionID.ThiefSwordCharr2:
            case (int)MinionID.ThiefSwordNorn1:
            case (int)MinionID.ThiefSwordNorn2:
            case (int)MinionID.ThiefSwordSylvari1:
            case (int)MinionID.ThiefSwordSylvari2:
                minion.OverrideName("Sword " + minion.Name);
                break;
            default:
                break;
        }
    }

    internal static void ComputeProfessionCombatReplayActors(PlayerActor player, ParsedEvtcLog log, CombatReplay replay)
    {
        Color color = Colors.Thief;
        (long start, long end) lifespan;

        // Prepare Shadow Portal
        var entranceDecorations = new List<AttachedDecoration>();
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.ThiefShadowPortalActiveEntrance, out var shadowPortalActiveEntrance))
        {
            var skill = new SkillModeDescriptor(player, Spec.Thief, PrepareShadowPortal, SkillModeCategory.Portal);
            foreach (EffectEvent enter in shadowPortalActiveEntrance)
            {
                lifespan = enter.ComputeLifespan(log, 8000, player.AgentItem, ShadowPortalOpenedBuff);
                AddCircleSkillDecoration(replay, enter, color, skill, lifespan, 90, EffectImages.PortalShadowPortalPrepare, 0.5, true);
            }
        }

        // Shadow Portal
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.ThiefShadowPortalActiveExit, out var shadowPortalActiveExit))
        {
            foreach (EffectEvent exit in shadowPortalActiveExit)
            {
                var skill = new SkillModeDescriptor(player, Spec.Thief, ShadowPortal, SkillModeCategory.Portal);
                lifespan = exit.ComputeLifespan(log, 8000, player.AgentItem, ShadowPortalOpenedBuff);
                var (circle, icon) = GetCircleSkillDecoration(exit, color, skill, lifespan, 90, EffectImages.PortalShadowPortalOpen, 0.5, true, 0.7f);
                AttachedDecoration? entranceDecoration = entranceDecorations.FirstOrDefault(x => exit.IsAtTime(x.Lifespan.start));
                if (entranceDecoration != null)
                {
                    replay.Decorations.Add(entranceDecoration.LineTo(icon, color, 0.5).UsingSkillMode(skill));
                }
                replay.Decorations.Add(circle);
                replay.Decorations.Add(icon);
            }
        }

        var prepSealArea = new SkillModeDescriptor(player, Spec.Thief, PrepareSealArea);
        var sealArea = new SkillModeDescriptor(player, Spec.Thief, SealArea, SkillModeCategory.ProjectileManagement | SkillModeCategory.CC);
        var prepPitfall = new SkillModeDescriptor(player, Spec.Thief, PreparePitfall);
        var pitfall = new SkillModeDescriptor(player, Spec.Thief, PitfallSkill, SkillModeCategory.CC);
        var prepThousandNeedles = new SkillModeDescriptor(player, Spec.Thief, PrepareThousandNeedles);
        var thousandNeedles = new SkillModeDescriptor(player, Spec.Thief, ThousandNeedles, SkillModeCategory.CC);

        AddPreparationDecorations(log, player, replay, prepSealArea, color, EffectGUIDs.ThiefPrepareSealArea, EffectImages.EffectPrepareSealArea, 300000);
        AddPreparationDecorations(log, player, replay, prepPitfall, color, EffectGUIDs.ThiefPreparePitfall, EffectImages.EffectPreparePitfall, 300000);
        AddPreparationDecorations(log, player, replay, prepThousandNeedles, color, EffectGUIDs.ThiefPrepareThousandNeedles, EffectImages.EffectPrepareThousandNeedles, 300000);
        // Activations
        AddPreparationDecorations(log, player, replay, sealArea, color, EffectGUIDs.ThiefSealArea, EffectImages.EffectSealArea, 8000);
        AddPreparationDecorations(log, player, replay, pitfall, color, EffectGUIDs.ThiefPitfall2, EffectImages.EffectPitfall, 4000);
        AddPreparationDecorations(log, player, replay, thousandNeedles, color, EffectGUIDs.ThiefThousandNeedles2, EffectImages.EffectThousandNeedles, 8000);

        // Shadow Refuge
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.ThiefShadowRefuge, out var shadowRefuges))
        {
            var skill = new SkillModeDescriptor(player, Spec.Thief, ShadowRefugeSkill, SkillModeCategory.ImportantBuffs | SkillModeCategory.Heal);
            foreach (EffectEvent effect in shadowRefuges)
            {
                lifespan = effect.ComputeLifespan(log, 4000);
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 240, EffectImages.EffectShadowRefuge);
            }
        }

        // Shadowstep
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.ThiefShadowstep, out var shadowstep))
        {
            var skill = new SkillModeDescriptor(player, Spec.Thief, Shadowstep);
            foreach (EffectEvent effect in shadowstep)
            {
                lifespan = effect.ComputeDynamicLifespan(log, 15000);
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 120, EffectImages.EffectShadowstep);
            }
        }

        // Choking Gas
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.ThiefChokingGas, out var chokingGas))
        {
            var skill = new SkillModeDescriptor(player, Spec.Thief, ChokingGas, SkillModeCategory.CC);
            foreach (EffectEvent effect in chokingGas)
            {
                lifespan = effect.ComputeLifespan(log, 3000);
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 240, EffectImages.EffectChokingGas);
            }
        }
    }

    private static void AddPreparationDecorations(ParsedEvtcLog log, PlayerActor player, CombatReplay replay, SkillModeDescriptor skill, Color color, Guid effectGuid, string image, long effectDuration)
    {
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, effectGuid, out var effects))
        {
            foreach (EffectEvent effect in effects)
            {
                (long start, long end) lifespan = effect.ComputeDynamicLifespan(log, effectDuration);
                float iconOpacity = skill.SkillID == SealArea || skill.SkillID == Pitfall || skill.SkillID == ThousandNeedles ? 0.7f : 0.5f;
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 240, image, 0.5, false, iconOpacity);
            }
        }
    }

}
