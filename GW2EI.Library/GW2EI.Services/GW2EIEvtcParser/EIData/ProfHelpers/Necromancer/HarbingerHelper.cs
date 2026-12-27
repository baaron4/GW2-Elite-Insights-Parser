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

namespace GW2EIEvtcParser.EIData;

internal static class HarbingerHelper
{

    internal static readonly List<InstantCastFinder> InstantCastFinder =
    [
        new BuffGainCastFinder(EnterHarbingerShroud, HarbingerShroud)
            .UsingBeforeWeaponSwap(),
        new BuffLossCastFinder(ExitHarbingerShroud, HarbingerShroud)
            .UsingBeforeWeaponSwap(),

        new DamageCastFinder(CascadingCorruptionDamage, CascadingCorruptionDamage)
            .UsingDisableWithEffectData()
            .UsingOrigin(EIData.InstantCastFinder.InstantCastOrigin.Trait)
            .WithBuilds(GW2Builds.EODBeta1, GW2Builds.July2026Balance),
        new EffectCastFinderByDst(CascadingCorruptionDamage, EffectGUIDs.HarbingerCascadingCorruption)
            .UsingDstSpecChecker(Spec.Harbinger)
            .UsingOrigin(EIData.InstantCastFinder.InstantCastOrigin.Trait)
            .WithBuilds(GW2Builds.EODBeta1, GW2Builds.July2026Balance),

        new EffectCastFinderByDst(DeathlyHaste, EffectGUIDs.HarbingerDeathlyHaste)
            .UsingDstSpecChecker(Spec.Harbinger)
            .UsingOrigin(EIData.InstantCastFinder.InstantCastOrigin.Trait)
            .WithBuilds(GW2Builds.EODBeta1, GW2Builds.July2026Balance),

        new EffectCastFinderByDst(ApproachingDoom, EffectGUIDs.HarbingerDoomApproaches)
            .UsingDstSpecChecker(Spec.Harbinger)
            .UsingOrigin(EIData.InstantCastFinder.InstantCastOrigin.Trait)
            .WithBuilds(GW2Builds.EODBeta1, GW2Builds.July2026Balance),

        new BuffGainCastFinder(Meltdown, Meltdown)
            .WithBuilds(GW2Builds.July2026Balance),
    ];


    internal static readonly IReadOnlyList<DamageModifierDescriptor> OutgoingDamageModifiers =
    [
        // Wicked Corruption (Blight)
        new BuffOnActorDamageModifier(Mod_WickedCorruption, Blight, "Wicked Corruption", "1% per blight stack", DamageSource.NoPets, 1.0, DamageType.Strike, DamageType.All, Source.Harbinger, ByStack, TraitImages.WickedCorruption, DamageModifierMode.All)
            .WithBuilds(GW2Builds.EODBeta1, GW2Builds.EODBeta4),
        new BuffOnActorDamageModifier(Mod_WickedCorruption, Blight, "Wicked Corruption", "0.5% per blight stack", DamageSource.NoPets, 0.5, DamageType.Strike, DamageType.All, Source.Harbinger, ByStack, TraitImages.WickedCorruption, DamageModifierMode.All)
            .WithBuilds(GW2Builds.EODBeta4, GW2Builds.March2024BalanceAndCerusLegendary),
        new BuffOnActorDamageModifier(Mod_WickedCorruption, Blight, "Wicked Corruption", "0.5% per blight stack", DamageSource.NoPets, 0.5, DamageType.Strike, DamageType.All, Source.Harbinger, ByStack, TraitImages.WickedCorruption, DamageModifierMode.sPvPWvW)
            .WithBuilds(GW2Builds.March2024BalanceAndCerusLegendary),
        new BuffOnActorDamageModifier(Mod_WickedCorruption, Blight, "Wicked Corruption", "1% per blight stack", DamageSource.NoPets, 1, DamageType.Strike, DamageType.All, Source.Harbinger, ByStack, TraitImages.WickedCorruption, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.March2024BalanceAndCerusLegendary),
        // Wicked Corruption (Crit with Torment)
        new BuffOnFoeDamageModifier(Mod_WickedCorruptionCrit, Torment, "Wicked Corruption (Crit)", "10% critical to foes with torment", DamageSource.NoPets, 10, DamageType.Strike, DamageType.All, Source.Harbinger, ByPresence, TraitImages.WickedCorruption, DamageModifierMode.All)
            .UsingChecker((evt, log) => evt.HasCrit)
            .WithBuilds(GW2Builds.EODRelease, GW2Builds.March2024BalanceAndCerusLegendary),
        new BuffOnFoeDamageModifier(Mod_WickedCorruptionCrit, Torment, "Wicked Corruption (Crit)", "10% critical to foes with torment", DamageSource.NoPets, 10, DamageType.Strike, DamageType.All, Source.Harbinger, ByPresence, TraitImages.WickedCorruption, DamageModifierMode.sPvPWvW)
            .UsingChecker((evt, log) => evt.HasCrit)
            .WithBuilds(GW2Builds.March2024BalanceAndCerusLegendary),
        new BuffOnFoeDamageModifier(Mod_WickedCorruptionCrit, Torment, "Wicked Corruption (Crit)", "12.5% critical to foes with torment", DamageSource.NoPets, 12.5, DamageType.Strike, DamageType.All, Source.Harbinger, ByPresence, TraitImages.WickedCorruption, DamageModifierMode.PvE)
            .UsingChecker((evt, log) => evt.HasCrit)
            .WithBuilds(GW2Builds.March2024BalanceAndCerusLegendary, GW2Builds.April2026Balancepocalypse),
        new BuffOnFoeDamageModifier(Mod_WickedCorruptionCrit, Torment, "Wicked Corruption (Crit)", "10% critical to foes with torment", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Harbinger, ByPresence, TraitImages.WickedCorruption, DamageModifierMode.PvE)
            .UsingChecker((evt, log) => evt.HasCrit)
            .WithBuilds(GW2Builds.April2026Balancepocalypse),
        // Septic Corruption
        new BuffOnActorDamageModifier(Mod_SepticCorruption, Blight, "Septic Corruption", "1% per blight stack", DamageSource.NoPets, 1.0, DamageType.Condition, DamageType.All, Source.Harbinger, ByStack, TraitImages.SepticCorruption, DamageModifierMode.All)
            .WithBuilds(GW2Builds.EODBeta1, GW2Builds.EODBeta4),
        new BuffOnActorDamageModifier(Mod_SepticCorruption, Blight, "Septic Corruption", "0.5% per blight stack", DamageSource.NoPets, 0.5, DamageType.Condition, DamageType.All, Source.Harbinger, ByStack, TraitImages.SepticCorruption, DamageModifierMode.All)
            .WithBuilds(GW2Builds.EODBeta4, GW2Builds.June2023BalanceAndSOTOBetaAndSilentSurfNM),
        new BuffOnActorDamageModifier(Mod_SepticCorruption, Blight, "Septic Corruption", "0.25% per blight stack", DamageSource.NoPets, 0.25, DamageType.Condition, DamageType.All, Source.Harbinger, ByStack, TraitImages.SepticCorruption, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.June2023BalanceAndSOTOBetaAndSilentSurfNM),
        new BuffOnActorDamageModifier(Mod_SepticCorruption, Blight, "Septic Corruption", "0.5% per blight stack", DamageSource.NoPets, 0.5, DamageType.Condition, DamageType.All, Source.Harbinger, ByStack, TraitImages.SepticCorruption, DamageModifierMode.sPvPWvW)
            .WithBuilds(GW2Builds.June2023BalanceAndSOTOBetaAndSilentSurfNM),
        // Meltdown
        new BuffOnActorDamageModifier(Mod_Meltdown, Meltdown, "Meltdown", "10%", DamageSource.NoPets, 10.0, DamageType.StrikeAndCondition, DamageType.All, Source.Harbinger, ByPresence, TraitImages.Meltdown, DamageModifierMode.All)
            .WithBuilds(GW2Builds.July2026Balance, GW2Builds.November2026Balance),
        new BuffOnActorDamageModifier(Mod_Meltdown, Meltdown, "Meltdown", "10%", DamageSource.NoPets, 10.0, DamageType.StrikeAndCondition, DamageType.All, Source.Harbinger, ByPresence, TraitImages.Meltdown, DamageModifierMode.sPvPWvW)
            .WithBuilds(GW2Builds.November2026Balance),
        new BuffOnActorDamageModifier(Mod_MeltdownStrike, Meltdown, "Meltdown", "10%", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Harbinger, ByPresence, TraitImages.Meltdown, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.November2026Balance),
        new BuffOnActorDamageModifier(Mod_MeltdownCondition, Meltdown, "Meltdown", "7%", DamageSource.NoPets, 7.0, DamageType.Condition, DamageType.All, Source.Harbinger, ByPresence, TraitImages.Meltdown, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.November2026Balance),
    ];

    internal static readonly IReadOnlyList<DamageModifierDescriptor> IncomingDamageModifiers =
    [
        new BuffOnActorDamageModifier(Mod_ImplacableFoe, ImplacableFoe, "Implacable Foe", "-50%", DamageSource.Incoming, -50, DamageType.Strike, DamageType.All, Source.Harbinger, ByPresence, TraitImages.ImplacableFoe, DamageModifierMode.All),
    ];

    internal static readonly IReadOnlyList<Buff> Buffs =
    [
        new Buff("Harbinger Shroud", HarbingerShroud, Source.Harbinger, BuffClassification.Other, SkillImages.HarbingerShroud),
        new Buff("Blight", Blight, Source.Harbinger, BuffStackType.Stacking, 25, BuffClassification.Other, TraitImages.Blight),
        new Buff("Implacable Foe", ImplacableFoe, Source.Harbinger, BuffClassification.Other, TraitImages.ImplacableFoe),
        new Buff("Cascading Corruption", CascadingCorruptionStackBuff, Source.Harbinger, BuffStackType.StackingConditionalLoss, 20, BuffClassification.Other, TraitImages.CascadingCorruptionStackBuff),
        new Buff("Meltdown", Meltdown, Source.Harbinger, BuffStackType.Queue, 9, BuffClassification.Other, TraitImages.Meltdown),
    ];

    private static readonly HashSet<long> _harbingerShroudTransform =
    [
        EnterHarbingerShroud, ExitHarbingerShroud
    ];

    public static bool IsHarbingerShroudTransform(long id)
    {
        return _harbingerShroudTransform.Contains(id);
    }

    internal static void ComputeProfessionCombatReplayActors(PlayerActor player, ParsedEvtcLog log, CombatReplay replay)
    {
        Color color = Colors.Necromancer;
        (long start, long end) lifespan;

        // Vital Draw
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.HarbingerVitalDrawAoE, out var vitalDraws))
        {
            var skill = new SkillModeDescriptor(player, Spec.Harbinger, VitalDraw, SkillModeCategory.CC);
            foreach (EffectEvent effect in vitalDraws)
            {
                lifespan = effect.ComputeLifespan(log, 3000);
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, (uint)(effect.Scale * 240), EffectImages.EffectVitalDraw);
            }
        }
    }
}
