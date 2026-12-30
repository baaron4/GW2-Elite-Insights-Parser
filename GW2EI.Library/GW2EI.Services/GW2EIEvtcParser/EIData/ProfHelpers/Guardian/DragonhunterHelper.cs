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

internal static class DragonhunterHelper
{

    internal static readonly List<InstantCastFinder> InstantCastFinder =
    [
        new EffectCastFinder(TestOfFaith, EffectGUIDs.DragonhunterTestOfFaith)
            .UsingSrcSpecChecker(Spec.Dragonhunter),
        new EffectCastFinder(FragmentsOfFaith, EffectGUIDs.DragonhunterFragmentsOfFaith)
            .UsingSrcSpecChecker(Spec.Dragonhunter),
    ];
    private const long BigGameHunterJusticeDuration = 12000;
    private static bool CheckTether(ParsedEvtcLog log, AgentItem src, AgentItem dst, long time)
    {
        var lastBigGameHunterApplyOnDst = log.CombatData.GetBuffApplyDataByIDBySrc(JusticeDragonhunter, src)
                .LastOrDefault(bae => bae.Time <= time && bae.To.Is(dst) && Math.Abs(bae.AppliedDuration - BigGameHunterJusticeDuration) < ServerDelayConstant);
        return lastBigGameHunterApplyOnDst != null;
    }

    private static bool TetherEarlyExit(SingleActor src, ParsedEvtcLog log)
    {
        // verify if trait was active at one point
        return !log.CombatData.GetBuffApplyDataByIDBySrc(JusticeDragonhunter, src.AgentItem)
            .Any(bae => Math.Abs(bae.AppliedDuration - BigGameHunterJusticeDuration) < ServerDelayConstant);
    }

    internal static readonly IReadOnlyList<DamageModifierDescriptor> OutgoingDamageModifiers =
    [
        // Zealot's Aggression
        new BuffOnFoeDamageModifier(Mod_ZealotsAggression, Crippled, "Zealot's Aggression", "10% on crippled target", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByPresence, TraitImages.ZealotsAggression, DamageModifierMode.All),
        // Big Game Hunter
        new BuffOnFoeDamageModifier(Mod_BigGameHunter, JusticeDragonhunter, "Big Game Hunter", "10% to tethered target", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByPresence, TraitImages.BigGameHunter, DamageModifierMode.PvEInstanceOnly)
            .WithBuffOnFoeFromActor()
            .WithBuilds(GW2Builds.StartOfLife, GW2Builds.October2018Balance)
            .UsingEarlyExit(TetherEarlyExit)
            .UsingChecker((x, log) => CheckTether(log, x.From, x.To, x.Time)),
        new BuffOnFoeDamageModifier(Mod_BigGameHunter, JusticeDragonhunter, "Big Game Hunter", "20% to tethered target", DamageSource.NoPets, 20.0, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByPresence, TraitImages.BigGameHunter, DamageModifierMode.PvEInstanceOnly)
            .WithBuffOnFoeFromActor()
            .WithBuilds(GW2Builds.October2018Balance, GW2Builds.February2020Balance)
            .UsingEarlyExit(TetherEarlyExit)
            .UsingChecker((x, log) => CheckTether(log, x.From, x.To, x.Time)),
        new BuffOnFoeDamageModifier(Mod_BigGameHunter, JusticeDragonhunter, "Big Game Hunter", "15% to tethered target", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByPresence, TraitImages.BigGameHunter, DamageModifierMode.PvEInstanceOnly)
            .WithBuffOnFoeFromActor()
            .WithBuilds(GW2Builds.February2020Balance, GW2Builds.May2023Balance)
            .UsingEarlyExit(TetherEarlyExit)
            .UsingChecker((x, log) => CheckTether(log, x.From, x.To, x.Time)),
        new BuffOnFoeDamageModifier(Mod_BigGameHunter, JusticeDragonhunter, "Big Game Hunter", "20% to tethered target", DamageSource.NoPets, 20.0, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByPresence, TraitImages.BigGameHunter, DamageModifierMode.PvEInstanceOnly)
            .WithBuffOnFoeFromActor()
            .WithBuilds(GW2Builds.May2023Balance, GW2Builds.February2025Balance)
            .UsingEarlyExit(TetherEarlyExit)
            .UsingChecker((x, log) => CheckTether(log, x.From, x.To, x.Time)),
        new BuffOnFoeDamageModifier(Mod_BigGameHunter, JusticeDragonhunter, "Big Game Hunter", "25% to tethered target", DamageSource.NoPets, 25.0, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByPresence, TraitImages.BigGameHunter, DamageModifierMode.PvEInstanceOnly)
            .WithBuffOnFoeFromActor()
            .WithBuilds(GW2Builds.February2025Balance)
            .UsingEarlyExit(TetherEarlyExit)
            .UsingChecker((x, log) => CheckTether(log, x.From, x.To, x.Time)),
        // Heavy Light (Disabled)
        new BuffOnFoeDamageModifier(Mod_HeavyLightDisabled, [Stun, Daze, Knockdown, Fear, Taunt], "Heavy Light (Disabled)", "15% to disabled foes", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByPresence, TraitImages.HeavyLight, DamageModifierMode.All)
            .UsingApproximate()
            .WithBuilds(GW2Builds.February2020Balance, GW2Builds.February2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDisabled, [Stun, Daze, Knockdown, Fear, Taunt], "Heavy Light (Disabled)", "15% to disabled foes", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByPresence, TraitImages.HeavyLight, DamageModifierMode.sPvPWvW)
            .UsingApproximate()
            .WithBuilds(GW2Builds.February2025Balance, GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDisabled, [Stun, Daze, Knockdown, Fear, Taunt], "Heavy Light (Disabled)", "20% to disabled foes", DamageSource.NoPets, 20.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByPresence, TraitImages.HeavyLight, DamageModifierMode.PvE)
            .UsingApproximate()
            .WithBuilds(GW2Builds.February2025Balance, GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDisabled, [Stun, Daze, Knockdown, Fear, Taunt, Exposed31589], "Heavy Light (Disabled)", "15% to disabled foes", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByPresence, TraitImages.HeavyLight, DamageModifierMode.sPvPWvW)
            .UsingApproximate()
            .WithBuilds(GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDisabled, [Stun, Daze, Knockdown, Fear, Taunt, Exposed31589], "Heavy Light (Disabled)", "20% to disabled foes", DamageSource.NoPets, 20.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByPresence, TraitImages.HeavyLight, DamageModifierMode.PvE)
            .UsingApproximate()
            .WithBuilds(GW2Builds.June2025Balance),
        // Heavy Light (Defiant)
        new BuffOnFoeDamageModifier(Mod_HeavyLightDefiant, [Stun, Daze, Knockdown, Fear, Taunt], "Heavy Light (Defiant)", "10% to defiant non disabled foes", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByAbsence, TraitImages.HeavyLight, DamageModifierMode.All)
            .UsingChecker((x, log) => x.To.GetCurrentBreakbarState(log, x.Time) != BreakbarState.None)
            .UsingApproximate()
            .WithBuilds(GW2Builds.November2022Balance, GW2Builds.February2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDefiant, [Stun, Daze, Knockdown, Fear, Taunt], "Heavy Light (Defiant)", "10% to defiant non disabled foes", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByAbsence, TraitImages.HeavyLight, DamageModifierMode.sPvPWvW)
            .UsingChecker((x, log) => x.To.GetCurrentBreakbarState(log, x.Time) != BreakbarState.None)
            .UsingApproximate()
            .WithBuilds(GW2Builds.February2025Balance, GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDefiant, [Stun, Daze, Knockdown, Fear, Taunt], "Heavy Light (Defiant)", "15% to defiant non disabled foes", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByAbsence, TraitImages.HeavyLight, DamageModifierMode.PvE)
            .UsingChecker((x, log) => x.To.GetCurrentBreakbarState(log, x.Time) != BreakbarState.None)
            .UsingApproximate()
            .WithBuilds(GW2Builds.February2025Balance, GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDefiant, [Stun, Daze, Knockdown, Fear, Taunt, Exposed31589], "Heavy Light (Defiant)", "10% to defiant non disabled foes", DamageSource.NoPets, 10.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByAbsence, TraitImages.HeavyLight, DamageModifierMode.sPvPWvW)
            .UsingChecker((x, log) => x.To.GetCurrentBreakbarState(log, x.Time) != BreakbarState.None)
            .UsingApproximate()
            .WithBuilds(GW2Builds.June2025Balance),
        new BuffOnFoeDamageModifier(Mod_HeavyLightDefiant, [Stun, Daze, Knockdown, Fear, Taunt, Exposed31589], "Heavy Light (Defiant)", "15% to defiant non disabled foes", DamageSource.NoPets, 15.0, DamageType.Strike, DamageType.Strike, Source.Dragonhunter, ByAbsence, TraitImages.HeavyLight, DamageModifierMode.PvE)
            .UsingChecker((x, log) => x.To.GetCurrentBreakbarState(log, x.Time) != BreakbarState.None)
            .UsingApproximate()
            .WithBuilds(GW2Builds.June2025Balance),
        // Pure of Sight unclear. Max is very likely to be 1200, as it is the maximum tooltip range for a DH but what is the distance at witch the minimum is reached? Is the scaling linear?
    ];

    internal static readonly IReadOnlyList<DamageModifierDescriptor> IncomingDamageModifiers =
    [
        // Hunter's Fortification
        new BuffOnActorDamageModifier(Mod_HuntersFortification, NumberOfConditions, "Hunter's Fortification", "-10%", DamageSource.Incoming, -10, DamageType.Strike, DamageType.All, Source.Dragonhunter, ByAbsence, TraitImages.HuntersFortification, DamageModifierMode.All),
    ];

    internal static readonly IReadOnlyList<Buff> Buffs =
    [
        new Buff("Justice (Dragonhunter)", JusticeDragonhunter, Source.Dragonhunter, BuffStackType.Stacking, 25, BuffClassification.Debuff, SkillImages.SpearOfLight),
        new Buff("Shield of Courage (Active)", ShieldOfCourageActive, Source.Dragonhunter, BuffClassification.Defensive, SkillImages.ShieldOfCourage),
        new Buff("Spear of Justice", SpearOfJustice, Source.Dragonhunter, BuffClassification.Other, SkillImages.SpearOfJustice),
        new Buff("Shield of Courage", ShieldOfCourage, Source.Dragonhunter, BuffClassification.Other, SkillImages.ShieldOfCourage),
        new Buff("Wings of Resolve", WingsOfResolveBuff, Source.Dragonhunter, BuffClassification.Other, SkillImages.WingsOfResolve),
        new Buff("Hunter's Mark", HuntersMark, Source.Dragonhunter, BuffClassification.Debuff, SkillImages.HuntersWard),
    ];

    internal static void ComputeProfessionCombatReplayActors(PlayerActor player, ParsedEvtcLog log, CombatReplay replay)
    {
        Color color = Colors.Guardian;

        var purification = new SkillModeDescriptor(player, Spec.Dragonhunter, Purification, SkillModeCategory.Heal);
        var fragmentsOfFaith = new SkillModeDescriptor(player, Spec.Dragonhunter, FragmentsOfFaith);
        var ligtsJudgment = new SkillModeDescriptor(player, Spec.Dragonhunter, LightsJudgment, SkillModeCategory.CC);
        var testOfFaith = new SkillModeDescriptor(player, Spec.Dragonhunter, TestOfFaith);
        var processionOfBlades = new SkillModeDescriptor(player, Spec.Dragonhunter, ProcessionOfBlades);
        var dragonsMaw = new SkillModeDescriptor(player, Spec.Dragonhunter, DragonsMaw, SkillModeCategory.CC);

        AddTrapDecoration(log, player, replay, purification, color, EffectGUIDs.DragonhunterPurification, EffectImages.EffectPurification);
        AddTrapDecoration(log, player, replay, fragmentsOfFaith, color, EffectGUIDs.DragonhunterFragmentsOfFaith, EffectImages.EffectFragmentsOfFaith);
        AddTrapDecoration(log, player, replay, ligtsJudgment, color, EffectGUIDs.DragonhunterLightsJudgment, EffectImages.EffectLightsJudgment);
        AddTrapDecoration(log, player, replay, testOfFaith, color, EffectGUIDs.DragonhunterTestOfFaith, EffectImages.EffectTestOfFaith);
        AddTrapDecoration(log, player, replay, processionOfBlades, color, EffectGUIDs.DragonhunterProcessionOfBlades, EffectImages.EffectProcessionOfBlades);
        AddTrapDecoration(log, player, replay, dragonsMaw, color, EffectGUIDs.DragonhunterDragonsMaw, EffectImages.EffectDragonsMaw);

        AddTrapActivationDecoration(log, player, replay, purification, color, EffectGUIDs.DragonhunterPurificationActivation, EffectImages.EffectPurification, 500);
        AddTrapActivationDecoration(log, player, replay, fragmentsOfFaith, color, EffectGUIDs.DragonhunterFragmentsOfFaithActivation, EffectImages.EffectFragmentsOfFaith, 500);
        AddTrapActivationDecoration(log, player, replay, ligtsJudgment, color, EffectGUIDs.DragonhunterLightsJudgmentActivation2, EffectImages.EffectLightsJudgment, 9000);
        AddTrapActivationDecoration(log, player, replay, testOfFaith, color, EffectGUIDs.DragonhunterTestOfFaithActivation, EffectImages.EffectTestOfFaith, 7000);
        AddTrapActivationDecoration(log, player, replay, processionOfBlades, color, EffectGUIDs.DragonhunterProcessionOfBladesActivation, EffectImages.EffectProcessionOfBlades, 5000);
        AddTrapActivationDecoration(log, player, replay, dragonsMaw, color, EffectGUIDs.DragonhunterDragonsMawActivation, EffectImages.EffectDragonsMaw, 7500);
    }

    private static void AddTrapDecoration(ParsedEvtcLog log, PlayerActor player, CombatReplay replay, SkillModeDescriptor skill, Color color, Guid effectGuid, string image)
    {
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, effectGuid, out var effects))
        {
            foreach (EffectEvent effect in effects)
            {
                (long start, long end) lifespan = effect.ComputeDynamicLifespan(log, effect.Duration);
                AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 180, image, 0.3, false, 0.3f);
            }
        }
    }

    private static void AddTrapActivationDecoration(ParsedEvtcLog log, PlayerActor player, CombatReplay replay, SkillModeDescriptor skill, Color color, Guid effectGuid, string image, long effectDuration)
    {
        if (log.CombatData.TryGetEffectEventsBySrcWithGUID(player.AgentItem, effectGuid, out var effects))
        {
            foreach (EffectEvent effect in effects)
            {
                (long start, long end) lifespan = effect.ComputeDynamicLifespan(log, effectDuration);
                if (skill.SkillID == TestOfFaith)
                {
                    AddDoughnutSkillDecoration(replay, effect, color, skill, lifespan, 230, 240, image, 0.5, false, 0.5f);
                }
                else
                {
                    AddCircleSkillDecoration(replay, effect, color, skill, lifespan, 240, image, 0.5, false, 0.5f);
                }
            }
        }
    }
}
