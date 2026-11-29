//! The Dragon's End Harvest Temple: the targets that C# creates (`HarvestTemple.HandleCriticalAgents`
//! and `IdentifyGreens`): the void dragons from the attack targets of the dragon gadget, and the
//! pushable void amalgamates (the hearts).

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as id;

use super::{AgentTable, Kept, Target, sc, spans, species_agents};

/// `ArcDPS` effect GUIDs the classification of the dragons looks at.
use ei_data::effect_guids as guid;

/// The dragons in the order of the fight.
const ORDER: [i32; 6] = [
    id::THE_DRAGON_VOID_JORMAG,
    id::THE_DRAGON_VOID_PRIMORDUS,
    id::THE_DRAGON_VOID_KRALKATORRIK,
    id::THE_DRAGON_VOID_MORDREMOTH,
    id::THE_DRAGON_VOID_ZHAITAN,
    id::THE_DRAGON_VOID_SOO_WON,
];

/// What is known about the dragons besides their targets.
#[derive(Debug, Clone, Default)]
pub struct HarvestFacts {
    /// The times Soo-Won is targetable: (start, end), by start.
    pub soo_won_targetable: Vec<(i64, i64)>,
}

/// One time window of a dragon gadget in which it can be attacked.
struct Window {
    start: i64,
    end: i64,
    /// The end without the fallback to the last time of the gadget.
    raw_end: i64,
}

/// The targets of the Harvest Temple that C# creates, and the facts the phases need.
#[must_use]
#[allow(clippy::too_many_lines)] // the classification of the dragons is one decision list
pub fn harvest_targets(
    kept: &Kept,
    table: AgentTable<'_>,
    offset: i64,
) -> (Vec<Target>, HarvestFacts) {
    if i32::from(kept.trigger_id) != 43_488 {
        return (Vec::new(), HarvestFacts::default());
    }
    let spans = spans(kept);
    let log_end = kept.log_end_time - offset;
    let lives = |ids: &[i32]| -> Vec<(i64, i64)> {
        let ids: Vec<u32> = ids.iter().map(|i| i.cast_unsigned()).collect();
        super::species_lifetimes(kept, table, offset, &ids)
            .into_iter()
            .map(|l| (l.0, l.1))
            .collect()
    };
    let missiles: Vec<(i64, i64)> = kept
        .events
        .iter()
        .filter(|e| e.state_change == sc::MISSILE_CREATE)
        .map(|e| (i64::from(e.skill_id), e.time - offset))
        .collect();
    let effects: Vec<([u8; 16], i64)> = crate::mechanics::effect_records(kept)
        .into_iter()
        .map(|e| (e.guid, e.time - offset))
        .collect();
    let has_missile = |s: i64, from: i64, to: i64| {
        missiles
            .iter()
            .any(|&(m, t)| m == s && (from..=to).contains(&t))
    };
    let has_effect = |g: [u8; 16], from: i64, to: i64| {
        effects
            .iter()
            .any(|&(e, t)| e == g && (from..=to).contains(&t))
    };
    let first_in =
        |l: &[(i64, i64)], from: i64, to: i64| l.iter().any(|f| from <= f.0 && to >= f.0);
    let aware_in =
        |l: &[(i64, i64)], from: i64, to: i64| l.iter().any(|f| !(to < f.0 || f.1 < from));
    let killable = lives(&[id::KILLABLE_VOID_AMALGAMATE]);
    let soo_won_adds = lives(&[
        id::VOID_ABOMINATION,
        id::VOID_COLDSTEEL,
        id::VOID_TANGLER,
        id::VOID_WARFORGED_VETERAN,
        id::VOID_OBLITERATOR,
        id::VOID_GOLIATH,
    ]);
    let giants = lives(&[id::VOID_GIANT]);
    let zhaitan_adds = lives(&[id::VOID_ROTSWARMER, id::ZHAITANS_REACH]);
    let skullpiercers = lives(&[id::VOID_SKULLPIERCER]);
    let brandbombers = lives(&[id::VOID_BRANDBOMBER]);
    let primordus_adds = lives(&[id::VOID_WARFORGED_ELITE, id::VOID_BURSTER]);
    let beams = lives(&[
        id::JORMAG_MOVING_FROST_BEAM_NORTH,
        id::JORMAG_MOVING_FROST_BEAM_CENTER,
    ]);
    let stormseers = lives(&[id::VOID_STORMSEER]);
    // the attack targets (source of the record) and their gadget (destination), by the first time
    // they are targetable
    let redirect = |a: u64| *kept.agent_redirection.get(&a).unwrap_or(&a);
    let mut groups: Vec<(u64, u64, Vec<Window>)> = Vec::new();
    for e in kept
        .events
        .iter()
        .filter(|e| e.state_change == sc::ATTACK_TARGET)
    {
        let (target, owner) = (redirect(e.src_agent), redirect(e.dst_agent));
        if groups.iter().any(|g| g.1 == target) {
            continue;
        }
        let mut changes: Vec<(i64, bool)> = Vec::new();
        for t in kept
            .events
            .iter()
            .filter(|t| t.state_change == sc::TARGETABLE && redirect(t.src_agent) == target)
        {
            let on = t.dst_agent == 1;
            if changes.last().is_none_or(|c| c.1 != on) {
                changes.push((t.time - offset, on));
            }
        }
        let owner_last = spans.get(&owner).map_or(log_end, |s| s.1 - offset);
        let windows: Vec<Window> = changes
            .iter()
            .enumerate()
            .filter(|(_, c)| c.1)
            .map(|(i, c)| {
                let off = changes[i + 1..]
                    .iter()
                    .find(|n| !n.1 && n.0 > c.0)
                    .map(|n| n.0);
                Window {
                    start: c.0,
                    end: off.unwrap_or(owner_last),
                    raw_end: off.unwrap_or(log_end),
                }
            })
            .collect();
        if !windows.is_empty() {
            groups.push((owner, target, windows));
        }
    }
    groups.sort_by_key(|g| g.2.iter().map(|w| w.start).min());
    let mut dragons: Vec<Target> = Vec::new();
    let mut facts = HarvestFacts::default();
    for (_, _, windows) in &groups {
        let mut i = 0;
        while i < windows.len() {
            let start = windows[i].start;
            let mut end = windows[i].end;
            let mut kind = id::THE_DRAGON_VOID_UNKNOWN;
            if has_effect(guid::HARVEST_TEMPLE_SOO_WON_CLAW_SLAP, start, end)
                || has_effect(guid::HARVEST_TEMPLE_TSUNAMI_SLAM_TAIL_INDICATOR, start, end)
                || has_effect(
                    guid::HARVEST_TEMPLE_SOO_WON_TSUNAMI_SLAM_CLAW_INDICATOR,
                    start,
                    end,
                )
                || first_in(&soo_won_adds, start, end)
            {
                if i + 1 < windows.len() {
                    let next_start = windows[i + 1].start;
                    // the split happened if the killable amalgamate lived in between
                    if aware_in(&killable, end, next_start) {
                        i += 1;
                        end = windows[i].end;
                    }
                }
                kind = id::THE_DRAGON_VOID_SOO_WON;
            } else if has_missile(skill::PUTRID_DELUGE, start, end)
                || has_effect(guid::HARVEST_TEMPLE_ZHAITAN_SCREAM_INDICATOR, start, end)
                || has_effect(guid::HARVEST_TEMPLE_ZHAITAN_TAIL_SLAM_IMPACT, start, end)
                || first_in(&giants, start - 17_000, end)
                || first_in(&zhaitan_adds, start, end)
            {
                kind = id::THE_DRAGON_VOID_ZHAITAN;
            } else if has_missile(skill::POISON_ROAR, start, end)
                || has_effect(guid::HARVEST_TEMPLE_MORDREMOTH_SHOCKWAVE1, start, end)
                || first_in(&skullpiercers, start, end)
            {
                kind = id::THE_DRAGON_VOID_MORDREMOTH;
            } else if has_missile(skill::CRYSTAL_BARRAGE, start, end)
                || has_effect(guid::HARVEST_TEMPLE_KRALKATORRIK_BEAM_INDICATOR, start, end)
                || first_in(&brandbombers, start - 11_000, end)
            {
                kind = id::THE_DRAGON_VOID_KRALKATORRIK;
            } else if has_effect(
                guid::HARVEST_TEMPLE_PRIMORDUS_LAVA_SLAM_HIT_INDICATOR,
                start,
                end,
            ) || has_effect(
                guid::HARVEST_TEMPLE_PRIMORDUS_JAWS_OF_DESTRUCTION_INDICATOR,
                start,
                end,
            ) || has_effect(
                guid::HARVEST_TEMPLE_PRIMORDUS_JAWS_OF_DESTRUCTION_DAMAGE,
                start,
                end,
            ) || first_in(&primordus_adds, start - 9_000, end)
            {
                kind = id::THE_DRAGON_VOID_PRIMORDUS;
            } else if has_missile(skill::BREATH_OF_JORMAG_SOUTH, start, end)
                || has_missile(skill::GRASP_OF_JORMAG, start, end)
                || aware_in(&beams, start, end)
                || first_in(&stormseers, start, end)
            {
                kind = id::THE_DRAGON_VOID_JORMAG;
            }
            if kind == id::THE_DRAGON_VOID_SOO_WON {
                // the times Soo-Won is targetable (every window that starts inside his life)
                for w in windows.iter().filter(|w| w.start >= start && w.end <= end) {
                    facts.soo_won_targetable.push((w.start, w.raw_end));
                }
            }
            dragons.push(Target {
                address: 0,
                addresses: Vec::new(),
                species: kind,
                first: start,
                last: end,
            });
            i += 1;
        }
    }
    complete_dragons(&mut dragons);
    // the pushable void amalgamates (the hearts) are the amalgamates that hold the void shell
    let mut out = dragons;
    for agent in species_agents(table, &spans, id::VOID_AMALGAMATE.cast_unsigned()) {
        let redirect = |a: u64| *kept.agent_redirection.get(&a).unwrap_or(&a);
        if kept.events.iter().any(|e| {
            e.state_change == sc::BUFF_APPLY
                && i64::from(e.skill_id) == skill::VOID_SHELL
                && e.src_agent != 0
                && redirect(e.src_agent) == agent.address
        }) {
            out.push(Target {
                address: agent.address,
                addresses: vec![agent.address],
                species: id::PUSHABLE_VOID_AMALGAMATE,
                first: agent.first - offset,
                last: agent.last - offset,
            });
        }
    }
    (out, facts)
}

/// Adds the dragons that are missing: each dragon should be followed by the next one in the
/// order of the fight; a wrong follower gets the expected species, a missing one is created as a
/// target that lives one millisecond at the end of the last dragon.
fn complete_dragons(dragons: &mut Vec<Target>) {
    let next_of = |species: i32| -> Option<i32> {
        ORDER
            .iter()
            .position(|&d| d == species)
            .and_then(|p| ORDER.get(p + 1).copied())
    };
    dragons.sort_by_key(|d| d.first);
    let mut index = 0;
    while index < dragons.len() {
        let current = dragons[index].clone();
        let Some(expected) = next_of(current.species) else {
            index += 1;
            continue;
        };
        if let Some(next) = dragons.get(index + 1) {
            if next.species == expected {
                index += 1;
                continue;
            }
            dragons[index + 1].species = expected;
            index += 1;
            continue;
        }
        let position = ORDER.iter().position(|&d| d == expected).unwrap_or(0);
        let missing = &ORDER[position..];
        let delta = i64::try_from(missing.len()).unwrap_or(0);
        for (k, &species) in (0_i64..).zip(missing) {
            dragons.push(Target {
                address: 0,
                addresses: Vec::new(),
                species,
                first: current.last - delta + k,
                last: current.last - delta + k + 1,
            });
        }
        index += 1;
    }
}

/// `HarvestTemple.IdentifyGreens`: the name of the agent C# creates for a green effect, from the
/// direction of the effect seen from the middle of the arena.
#[must_use]
pub fn harvest_green(guid: [u8; 16], position: Option<[f32; 3]>) -> Option<&'static str> {
    const CENTER: [f32; 2] = [600.0, -20_400.0];
    const THRESHOLD: f32 = 0.01;
    const GREENS: [(f32, &str); 12] = [
        (0.0, "Jormag Green E"),
        (std::f32::consts::PI, "Jormag Green W"),
        (-1.279_339_5, "Jormag Green SE"),
        (0.399_781_1, "Primordus Green NE"),
        (2.731_465_3, "Primordus Green NW"),
        (1.314_088, "Primordus Green N"),
        (0.631_690_6, "Zhaitan Green NE"),
        (2.485_897, "Zhaitan Green NW"),
        (-1.554_131_1, "Zhaitan Green S"),
        (0.37, "Soo-Won Green NE"),
        (-0.572_966_1, "Soo-Won Green SE"),
        (-1.449_177_3, "Soo-Won Green S"),
    ];
    if ![
        guid::HARVEST_TEMPLE_GREEN,
        guid::HARVEST_TEMPLE_SUCCESS_GREEN,
        guid::HARVEST_TEMPLE_FAILED_GREEN,
    ]
    .contains(&guid)
    {
        return None;
    }
    let [x, y, _] = position?;
    let angle = (y - CENTER[1]).atan2(x - CENTER[0]);
    GREENS
        .iter()
        .find(|(a, _)| (angle - a).abs() < THRESHOLD)
        .map(|g| g.1)
}
