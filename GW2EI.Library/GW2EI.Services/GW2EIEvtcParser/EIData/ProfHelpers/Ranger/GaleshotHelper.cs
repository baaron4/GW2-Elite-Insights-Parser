using GW2EIEvtcParser.ParsedData;
using GW2EIEvtcParser.ParserHelpers;
using static GW2EIEvtcParser.ArcDPSEnums;
using static GW2EIEvtcParser.DamageModifierIDs;
using static GW2EIEvtcParser.EIData.Buff;
using static GW2EIEvtcParser.EIData.DamageModifiersUtils;
using static GW2EIEvtcParser.EIData.ProfHelper;
using static GW2EIEvtcParser.ParserHelper;
using static GW2EIEvtcParser.SkillIDs;

namespace GW2EIEvtcParser.EIData;

internal static class GaleshotHelper
{
    internal static readonly List<InstantCastFinder> InstantCastFinder =
    [
        new EffectCastFinder(SummonCycloneBow, EffectGUIDs.GaleshotSummonCycloneBow)
            .UsingDstSpecChecker(Spec.Galeshot)
            .UsingBeforeWeaponSwap(),
        new EffectCastFinderByDst(DismissCycloneBow, EffectGUIDs.GaleshotDismissCycloneBow)
            .UsingDstSpecChecker(Spec.Galeshot)
            .UsingBeforeWeaponSwap(),
        new DamageCastFinder(WutheringWindSkill, WutheringWindSkill),
    ];

    internal static readonly IReadOnlyList<DamageModifierDescriptor> OutgoingDamageModifiers =
    [
        // Wind Force
        new BuffOnActorDamageModifier(Mod_WindForce, WindForce, "Wind Force (Gale Force)", "3% stacking", DamageSource.NoPets, 3.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByStack, BuffImages.WindForce, DamageModifierMode.PvE),
        new BuffOnActorDamageModifier(Mod_WindForce, WindForce, "Wind Force (Gale Force)", "2% stacking", DamageSource.NoPets, 2.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByStack, BuffImages.WindForce, DamageModifierMode.sPvPWvW),
        // Gale Force
        new BuffOnActorDamageModifier(Mod_GaleForce, GaleForce, "Gale Force", "25%", DamageSource.NoPets, 25.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByPresence, TraitImages.GaleForce, DamageModifierMode.PvE),
        new BuffOnActorDamageModifier(Mod_GaleForce, GaleForce, "Gale Force", "15%", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByPresence, TraitImages.GaleForce, DamageModifierMode.sPvPWvW),
        // Bird of Prey
        new BuffOnActorDamageModifier(Mod_BirdOfPrey, [Swiftness, Superspeed], "Bird of Prey", "10% while under swiftness or superspeed", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByPresence, TraitImages.GaleForce, DamageModifierMode.All)
            .WithBuilds(GW2Builds.OctoberVoERelease, GW2Builds.December2025Balance),
        new BuffOnActorDamageModifier(Mod_BirdOfPrey, [Swiftness, Superspeed], "Bird of Prey", "10% while under swiftness or superspeed", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByPresence, TraitImages.GaleForce, DamageModifierMode.sPvPWvW)
            .WithBuilds(GW2Builds.December2025Balance),
        new BuffOnActorDamageModifier(Mod_BirdOfPrey, [Swiftness, Superspeed], "Bird of Prey", "5% while under swiftness or superspeed", DamageSource.NoPets, 5.0, DamageType.Strike, DamageType.All, Source.Galeshot, ByPresence, TraitImages.GaleForce, DamageModifierMode.PvE)
            .WithBuilds(GW2Builds.December2025Balance),
        // Flock Together    
        new DamageLogDamageModifier(Mod_FlockTogether_Pet, "Flock Together (Pets)", "25% for feathered pets", DamageSource.PetsOnly, 25.0, DamageType.All, DamageType.All, Source.Ranger, TraitImages.FlockTogether, (x, log) => RangerHelper.IsJuvenileAvianPet(x.From) || RangerHelper.IsJuvenileMoaPet(x.From), DamageModifierMode.PvE)
            .UsingEarlyExit((a, log) => {
                return !a.GetMinions(log).Any(x => RangerHelper.IsJuvenileAvianPet(x.ReferenceAgentItem) || RangerHelper.IsJuvenileMoaPet(x.ReferenceAgentItem));
            })
            .WithBuilds(GW2Builds.August2025VoEBeta),
        new DamageLogDamageModifier(Mod_FlockTogether_Pet, "Flock Together (Pets)", "15% for feathered pets", DamageSource.PetsOnly, 15.0, DamageType.All, DamageType.All, Source.Ranger, TraitImages.FlockTogether, (x, log) => RangerHelper.IsJuvenileAvianPet(x.From) || RangerHelper.IsJuvenileMoaPet(x.From), DamageModifierMode.sPvPWvW)
            .UsingEarlyExit((a, log) => {
                return !a.GetMinions(log).Any(x => RangerHelper.IsJuvenileAvianPet(x.ReferenceAgentItem) || RangerHelper.IsJuvenileMoaPet(x.ReferenceAgentItem));
            })
            .WithBuilds(GW2Builds.August2025VoEBeta),
    ];

    internal static readonly IReadOnlyList<DamageModifierDescriptor> IncomingDamageModifiers = [];

    internal static readonly IReadOnlyList<Buff> Buffs =
    [
        new Buff("Wind Force", WindForce, Source.Galeshot, BuffStackType.Stacking, 5, BuffClassification.Other, BuffImages.WindForce),
        new Buff("Gale Force", GaleForce, Source.Galeshot, BuffClassification.Other, TraitImages.GaleForce),
        new Buff("Wuthering Wind", WutheringWindBuff, Source.Galeshot, BuffClassification.Other, TraitImages.WutheringWind), // TODO PoV?
    ];

    private static readonly HashSet<long> _cycloneBows =
    [
        SummonCycloneBow, DismissCycloneBow
    ];

    public static bool IsCycloneBowTransformation(long id)
    {
        return _cycloneBows.Contains(id);
    }

    internal static void ComputeProfessionCombatReplayActors(PlayerActor player, ParsedEvtcLog log, CombatReplay replay)
    {
        Color color = Colors.Ranger;
        (long start, long end) lifespan;

        // Mistral
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, EffectGUIDs.GaleshotMistral, out var mistral))
        {
            var skill = new SkillModeDescriptor(player, Spec.Galeshot, MistralSkill);
            foreach (EffectEvent effect in mistral)
            {
                lifespan = effect.ComputeLifespan(log, 6000);
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 300, EffectImages.EffectMistral);
            }
        }
    }
}
