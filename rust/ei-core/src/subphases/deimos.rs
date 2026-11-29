//! Deimos.

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, PHASE_TIME_LIMIT, SubPhase, sc};
use crate::encounter::DeimosFacts;

impl Fight<'_> {
    /// Deimos: the pre event, the main fight, the phases above and below 10% of his health, the
    /// phases of the three Sauls and the bursts of his unnatural signet.
    pub(super) fn deimos(&self, main: usize, facts: DeimosFacts) -> Vec<SubPhase> {
        /// `PreEventConsiderationConstant`.
        const PRE_EVENT: i64 = 5000;
        const ADDS: [i32; 3] = [species::THIEF, species::DRUNKARD, species::GAMBLER];
        let end = self.duration;
        let deimos = &self.targets[main];
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        let fight_start = self
            .kept
            .events
            .iter()
            .find(|e| {
                e.state_change == sc::BUFF_REMOVE_ALL
                    && i64::from(e.skill_id) == skill::SPAWN_PROTECTION
                    && e.src_agent != 0
                    && deimos.addresses.contains(&self.redirect(e.src_agent))
            })
            .map(|e| e.time - self.offset)
            .filter(|&t| t > PRE_EVENT)
            .unwrap_or(0);
        let has_npc_update = self
            .kept
            .events
            .iter()
            .any(|e| e.state_change == sc::LOG_NPC_UPDATE);
        let mut phases = Vec::new();
        let ten = facts.ten_percent.unwrap_or(i64::MAX);
        // C# lets Deimos live to the end of the log and spawn again at the body of the 10% phase
        let add_deimos = |phase: &mut SubPhase| {
            self.add_target(phase, main);
            if phase.end.min(end) - phase.start.max(ten) > 0 && !phase.targets.contains(&main) {
                phase.targets.push(main);
            }
        };
        if has_npc_update && facts.pre_event {
            let mut pre = new(0, fight_start);
            self.add_targets_of(&mut pre, &[species::DEMONIC_BOND]);
            if pre.targets.is_empty() {
                self.add_targets_of(&mut pre, &[species::DUMMY_TARGET]);
            }
            phases.push(pre);
            let mut whole = new(fight_start, end);
            add_deimos(&mut whole);
            self.add_targets_of(&mut whole, &ADDS);
            phases.push(whole);
        }
        // above and below 10% of the health
        let invul = self
            .buff_times_on(deimos, skill::DETERMINED762, true)
            .first()
            .copied();
        if invul.is_some() || facts.ten_percent.is_some() {
            let mut above = new(fight_start, invul.unwrap_or(ten));
            add_deimos(&mut above);
            phases.push(above);
            if end - ten > PHASE_TIME_LIMIT {
                let mut below = new(ten, end);
                add_deimos(&mut below);
                phases.push(below);
            }
        }
        // the Sauls
        for (index, target) in self.targets.iter().enumerate() {
            if ADDS.contains(&target.species) {
                let mut add = new(target.first - 1000, (target.last + 1000).min(end));
                self.add_target(&mut add, index);
                self.fit(&mut add);
                // Deimos is added after the fit so that he does not disturb it
                add_deimos(&mut add);
                phases.push(add);
            }
        }
        // the bursts: each application of the unnatural signet lasts as long as it says, unless it is
        // removed or applied again first
        let signets = self.signet_events(deimos);
        for (i, &(start, expires, apply)) in signets.iter().enumerate() {
            if !apply {
                continue;
            }
            let stop = signets[i + 1..].iter().map(|s| s.0).fold(expires, i64::min);
            // the buff ends with the first body of Deimos
            let cap = if start < ten { deimos.last } else { end };
            let mut burst = new(start.max(0), stop.min(cap).min(end));
            add_deimos(&mut burst);
            phases.push(burst);
        }
        phases
    }

    /// The applications (start, expiry, true) and removals (time, time, false) of the unnatural signet
    /// on Deimos.
    fn signet_events(&self, deimos: &crate::encounter::Target) -> Vec<(i64, i64, bool)> {
        self.kept
            .events
            .iter()
            .filter(|e| i64::from(e.skill_id) == skill::UNNATURAL_SIGNET)
            .filter_map(|e| {
                let on = |a: u64| a != 0 && deimos.addresses.contains(&self.redirect(a));
                match e.state_change {
                    sc::BUFF_APPLY if on(e.dst_agent) => Some((
                        e.time - self.offset,
                        e.time - self.offset + i64::from(e.value),
                        true,
                    )),
                    sc::BUFF_REMOVE_ALL if on(e.src_agent) => {
                        Some((e.time - self.offset, e.time - self.offset, false))
                    }
                    _ => None,
                }
            })
            .collect()
    }
}
