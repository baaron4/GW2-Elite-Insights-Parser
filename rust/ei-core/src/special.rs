//! `LogLogic.SpecialDamageEventProcess`: damage events that an encounter rewrites after parsing.

use crate::generated::state_change as sc;
use crate::keep::Kept;
use crate::offense::classify;
use crate::rules::{dst_is_agent, src_is_agent};
use std::collections::{HashMap, HashSet};

/// `SkillIDs.FanaticalResilience`.
const FANATICAL_RESILIENCE: u32 = 38_226;
/// `TargetID.Samarog`.
const SAMAROG: u16 = 17_188;
/// `TargetID.Slothasor` and `TargetID.Matthias`.
const SLOTHASOR: u16 = 16_123;
const MATTHIAS: u16 = 16_115;
/// `SkillIDs.MagicTransformation` (a player becomes a slubling) and `SkillIDs.MatthiasSacrifice`.
const MAGIC_TRANSFORMATION: u32 = 34_362;
const MATTHIAS_SACRIFICE: u32 = 34_442;
/// `TargetID.ConjuredAmalgamate` and `SkillIDs.ConjuredSlashPlayer`.
const CONJURED_AMALGAMATE: u16 = 43_974;
const CONJURED_SLASH_PLAYER: u32 = 52_370;
/// The address of the custom sword agent (`CreateCustomSwordAgent`); no real agent has it.
const SWORD_AGENT: u64 = u64::MAX - 1_000_000;
/// `ParserHelper.ServerDelayConstant`.
const SERVER_DELAY: i64 = 10;

/// Links minions to their masters (`FindAgentMaster` of `CompleteAgentsAndLogData`): the master of
/// an agent is the agent with the master instance id of its last record that names one and is
/// known at that time; the final master is the end of the chain. Players have no master.
pub fn find_minions(kept: &mut Kept, players: &[u64], swarms: &[u64]) {
    let spans = crate::encounter::spans(kept);
    let redirect = |a: u64| *kept.agent_redirection.get(&a).unwrap_or(&a);
    // the instance id of every agent: the first one its records carry
    let mut instids: HashMap<u64, u16> = HashMap::new();
    for e in &kept.events {
        if src_is_agent(e.state_change) && e.src_agent != 0 && e.src_instid != 0 {
            instids.entry(redirect(e.src_agent)).or_insert(e.src_instid);
        }
        if dst_is_agent(e.state_change) && e.dst_agent != 0 && e.dst_instid != 0 {
            instids.entry(redirect(e.dst_agent)).or_insert(e.dst_instid);
        }
    }
    let mut by_instid: HashMap<u16, Vec<(i64, u64)>> = HashMap::new();
    for (&address, &instid) in &instids {
        if let Some(&(first, _)) = spans.get(&address) {
            by_instid.entry(instid).or_default().push((first, address));
        }
    }
    for list in by_instid.values_mut() {
        list.sort_unstable();
    }
    let master_at = |instid: u16, time: i64| {
        by_instid.get(&instid).and_then(|list| {
            list.iter()
                .find(|&&(first, address)| {
                    first <= time && spans.get(&address).is_some_and(|&(_, last)| time <= last)
                })
                .map(|&(_, address)| address)
        })
    };
    let mut masters: HashMap<u64, u64> = HashMap::new();
    let mut link = |minion: u64, master: Option<u64>| {
        let Some(master) = master else {
            return;
        };
        if players.contains(&minion) || master == minion {
            return;
        }
        // no cycles
        let mut current = master;
        while let Some(&next) = masters.get(&current) {
            if next == minion {
                return;
            }
            current = next;
        }
        masters.insert(minion, master);
    };
    for e in &kept.events {
        if src_is_agent(e.state_change) && e.src_agent != 0 && e.src_master_instid != 0 {
            link(
                redirect(e.src_agent),
                master_at(e.src_master_instid, e.time),
            );
        }
        if dst_is_agent(e.state_change) && e.dst_agent != 0 && e.dst_master_instid != 0 {
            link(
                redirect(e.dst_agent),
                master_at(e.dst_master_instid, e.time),
            );
        }
    }
    let mut finals = HashMap::new();
    for &minion in masters.keys() {
        let mut current = minion;
        while let Some(&next) = masters.get(&current) {
            current = next;
        }
        finals.insert(minion, current);
    }
    // `BanditTrio.RedirectInsectSwarmsToCustomMaster`: the swarms belong to a custom agent
    for swarm in swarms {
        finals.remove(swarm);
    }
    kept.minions = finals;
}

/// Applies the rewrites of the encounter to the kept records; `players` are the addresses of the
/// squad players.
pub fn process(kept: &mut Kept, players: &[u64], table: evtc_ingest::AgentTable<'_>) {
    match kept.trigger_id {
        SAMAROG => fanatical_resilience(kept),
        SLOTHASOR => redirect_incoming_damage(kept, MAGIC_TRANSFORMATION, players),
        MATTHIAS => redirect_incoming_damage(kept, MATTHIAS_SACRIFICE, players),
        CONJURED_AMALGAMATE => conjured_sword(kept),
        GUARDIANS_GLADE => kela_ambush_kills(kept, players, table),
        _ => {}
    }
}

/// Trigger id of Kela and the species of what she eats.
const GUARDIANS_GLADE: u16 = 27_124;
const KELA: i64 = 27_124;
const DOWNED_CROCODILIAN: i64 = 27_658;
const CURSED_ARTIFACT: i64 = 27_663;
/// `ArcDPSGenericKill`.
const GENERIC_KILL: u32 = 23_288;

/// `GuardiansGlade.OverrideGenericKillAmbushKillingBlows`: a killing blow without a source on a
/// downed crocodilian, or on the artifact or a player that is a foe, comes from the Kela that is
/// around at the same time.
fn kela_ambush_kills(kept: &mut Kept, players: &[u64], table: evtc_ingest::AgentTable<'_>) {
    let species = crate::encounter::species_by_address(table);
    let spans = crate::encounter::spans(kept);
    let mut kelas: Vec<u64> = species
        .iter()
        .filter(|(_, s)| **s == KELA)
        .map(|(a, _)| *a)
        .filter(|a| spans.contains_key(a))
        .collect();
    kelas.sort_unstable();
    let redirect = |kept: &Kept, a: u64| *kept.agent_redirection.get(&a).unwrap_or(&a);
    let mut rewrites: Vec<(usize, u64)> = Vec::new();
    for (i, e) in kept.events.iter().enumerate() {
        if e.state_change != sc::COMBAT
            || e.skill_id != GENERIC_KILL
            || e.is_buff != 0
            || e.src_instid != 0
            || e.dst_agent == 0
        {
            continue;
        }
        let dst = redirect(kept, e.dst_agent);
        let croc = species.get(&dst) == Some(&DOWNED_CROCODILIAN);
        let eatable =
            (species.get(&dst) == Some(&CURSED_ARTIFACT) || players.contains(&dst)) && e.iff == 1;
        if !(croc || eatable) {
            continue;
        }
        let Some(&(first, last)) = spans.get(&dst) else {
            continue;
        };
        let kela = kelas.iter().copied().find(|k| {
            spans
                .get(k)
                .is_some_and(|&(kf, kl)| !(last < kf || kl < first))
        });
        if let Some(kela) = kela {
            rewrites.push((i, kela));
        }
    }
    for (i, kela) in rewrites {
        kept.events[i].src_agent = kela;
    }
}

/// `Samarog.SpecialDamageEventProcess`: a hit that deals no damage to an agent with Fanatical
/// Resilience was absorbed. The record becomes an absorbed hit (`MakeIntoAbsorbed`).
fn fanatical_resilience(kept: &mut Kept) {
    let redirect = |kept: &Kept, a: u64| *kept.agent_redirection.get(&a).unwrap_or(&a);
    let mut buffed: HashSet<u64> = HashSet::new();
    for e in &kept.events {
        if e.skill_id == FANATICAL_RESILIENCE
            && matches!(e.state_change, sc::BUFF_APPLY | sc::BUFF_INITIAL)
            && e.dst_agent != 0
        {
            buffed.insert(redirect(kept, e.dst_agent));
        }
    }
    // the segments of the buff per agent (`GetBuffApplyRemoveSequence`, pairs of apply and remove)
    let mut segments: HashMap<u64, Vec<(i64, i64)>> = HashMap::new();
    for &agent in &buffed {
        // (time, is apply)
        let main: Vec<(i64, bool)> = kept
            .events
            .iter()
            .filter(|e| e.skill_id == FANATICAL_RESILIENCE)
            .filter_map(|e| match e.state_change {
                sc::BUFF_APPLY | sc::BUFF_INITIAL
                    if e.dst_agent != 0 && redirect(kept, e.dst_agent) == agent =>
                {
                    Some((e.time, true))
                }
                sc::BUFF_REMOVE_ALL if e.src_agent != 0 && redirect(kept, e.src_agent) == agent => {
                    Some((e.time, false))
                }
                _ => None,
            })
            .collect();
        let mut filtered: Vec<(i64, bool)> = Vec::new();
        let mut need_start = true;
        for (i, &(time, apply)) in main.iter().enumerate() {
            if need_start && apply {
                need_start = false;
                if let Some(&(previous, _)) = filtered.last()
                    && time - previous < SERVER_DELAY
                {
                    filtered.pop();
                    continue;
                }
                filtered.push((time, true));
            } else if !need_start && !apply && main.get(i + 1).is_none_or(|next| next.1) {
                need_start = true;
                filtered.push((time, false));
            }
        }
        let list = filtered
            .chunks(2)
            .map(|pair| (pair[0].0, pair.get(1).map_or(i64::MAX, |p| p.0)))
            .collect();
        segments.insert(agent, list);
    }
    let redirection = kept.agent_redirection.clone();
    for e in &mut kept.events {
        if e.state_change != sc::COMBAT || e.dst_agent == 0 {
            continue;
        }
        let dst = *redirection.get(&e.dst_agent).unwrap_or(&e.dst_agent);
        let Some(list) = segments.get(&dst) else {
            continue;
        };
        let Some(ev) = classify(e) else {
            continue;
        };
        if ev.has_hit && ev.health == 0 && list.iter().any(|&(s, end)| e.time >= s && e.time <= end)
        {
            // an absorbed hit: no result of a hit, no shield damage
            e.result = 6;
            e.is_shields = 0;
        }
    }
}

/// `Slothasor.FindSlublingTransformations` and `Matthias.FindSacrifices`: while a player is
/// transformed into a slubling or sacrificed, the damage they take belongs to a custom agent
/// that stands in for them (`RedirectDamageAndCopyRemainingFromSrcToDst`). The window runs from
/// the application of the buff to 100 ms after its removal; the n-th application is paired with
/// the n-th removal of the buff, whoever holds it.
fn redirect_incoming_damage(kept: &mut Kept, buff: u32, players: &[u64]) {
    let redirect = |kept: &Kept, a: u64| *kept.agent_redirection.get(&a).unwrap_or(&a);
    let starts: Vec<(i64, u64)> = kept
        .events
        .iter()
        .filter(|e| {
            e.skill_id == buff
                && matches!(
                    e.state_change,
                    sc::BUFF_APPLY | sc::BUFF_CHANGE | sc::BUFF_INITIAL
                )
                && e.dst_agent != 0
        })
        .map(|e| (e.time, redirect(kept, e.dst_agent)))
        .collect();
    let ends: Vec<i64> = kept
        .events
        .iter()
        .filter(|e| e.skill_id == buff && e.state_change == sc::BUFF_REMOVE_ALL)
        .map(|e| e.time)
        .collect();
    let log_end = kept.log_end_time;
    // the stand-in agents get addresses no real agent has
    let windows: Vec<(u64, i64, i64, u64)> = starts
        .iter()
        .enumerate()
        .filter(|(_, (_, player))| players.contains(player))
        .map(|(i, &(start, player))| {
            let end = ends.get(i).copied().unwrap_or(log_end) + 100;
            (player, start, end, u64::MAX - i as u64)
        })
        .collect();
    let redirection = kept.agent_redirection.clone();
    // everything else that involves the player is copied to the stand-in
    let mut copies = Vec::new();
    for &(player, start, end, stand_in) in &windows {
        for e in &kept.events {
            if e.state_change == sc::COMBAT || e.time < start || e.time > end {
                continue;
            }
            let from_player = src_is_agent(e.state_change)
                && e.src_agent != 0
                && *redirection.get(&e.src_agent).unwrap_or(&e.src_agent) == player;
            let to_player = dst_is_agent(e.state_change)
                && e.dst_agent != 0
                && *redirection.get(&e.dst_agent).unwrap_or(&e.dst_agent) == player;
            if from_player || to_player {
                let mut copy = *e;
                if to_player {
                    copy.dst_agent = stand_in;
                }
                if from_player {
                    copy.src_agent = stand_in;
                }
                copies.push(copy);
            }
        }
    }
    for e in &mut kept.events {
        if e.state_change != sc::COMBAT || e.dst_agent == 0 {
            continue;
        }
        let dst = *redirection.get(&e.dst_agent).unwrap_or(&e.dst_agent);
        if let Some(&(_, _, _, stand_in)) = windows
            .iter()
            .find(|&&(player, start, end, _)| player == dst && e.time >= start && e.time <= end)
        {
            e.dst_agent = stand_in;
        }
    }
    if !copies.is_empty() {
        kept.events.extend(copies);
        kept.events.sort_by_key(|e| e.time);
    }
}

/// `ConjuredAmalgamate.CreateCustomSwordAgent`: the slash of a conjured sword belongs to one
/// custom agent without a master, not to the player who carries the sword.
fn conjured_sword(kept: &mut Kept) {
    for e in &mut kept.events {
        if e.state_change == sc::COMBAT && e.skill_id == CONJURED_SLASH_PLAYER {
            e.src_agent = SWORD_AGENT;
            e.src_master_instid = 0;
        }
    }
}
