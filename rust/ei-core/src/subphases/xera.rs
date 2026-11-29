//! Xera.

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, SubPhase, sc};

impl Fight<'_> {
    /// Xera: the pre event (with the fake Xera), the main fight, the phase before the split, the
    /// gliding to the second Xera and the phase after it.
    pub(super) fn xera(
        &self,
        main: usize,
        fake_xera_firsts: &[i64],
        xera2_firsts: &[i64],
    ) -> Vec<SubPhase> {
        let end = self.duration;
        let xera = &self.targets[main];
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        let mut phases = Vec::new();
        let mut fight_start = 0;
        // with the pre event (`StartStatus.Normal`: logs with a log NPC update and a fake Xera)
        let has_npc_update = self
            .kept
            .events
            .iter()
            .any(|e| e.state_change == sc::LOG_NPC_UPDATE);
        if has_npc_update && !fake_xera_firsts.is_empty() {
            if fake_xera_firsts.iter().any(|&f| f <= xera.first)
                && let Some(enter) = self
                    .of_target(xera, &[sc::ENTER_COMBAT])
                    .map(|e| e.time - self.offset)
                    .next()
            {
                fight_start = enter.max(0);
            }
            let mut pre = new(0, fight_start);
            self.add_targets_of(
                &mut pre,
                &[
                    species::BLOODSTONE_SHARD_BUTTON,
                    species::BLOODSTONE_SHARD_RIFT,
                ],
            );
            if pre.targets.is_empty() {
                self.add_targets_of(&mut pre, &[species::DUMMY_TARGET]);
            }
            phases.push(pre);
            let mut whole = new(fight_start, end);
            self.add_target(&mut whole, main);
            phases.push(whole);
        }
        // the split
        let invul = self
            .buff_times_on(xera, skill::DETERMINED762, true)
            .first()
            .copied()
            .or_else(|| {
                self.buff_times_on(xera, skill::SPAWN_PROTECTION, true)
                    .first()
                    .copied()
            });
        let Some(invul) = invul else {
            return phases;
        };
        let mut before = new(fight_start, invul);
        self.add_target(&mut before, main);
        phases.push(before);
        let mut gliding_end = end;
        if let Some(&second) = xera2_firsts.first() {
            gliding_end = self
                .of_target(xera, &[sc::POSITION])
                .map(|e| e.time - self.offset)
                .find(|&t| t >= second + 500)
                .unwrap_or(second);
            let mut after = new(gliding_end, end);
            self.add_target(&mut after, main);
            self.add_targets_of(&mut after, &[species::BLOODSTONE_SHARD_MAIN_FIGHT]);
            phases.push(after);
        }
        let mut gliding = new(invul, gliding_end);
        self.add_targets_of(&mut gliding, &[species::CHARGED_BLOODSTONE]);
        phases.push(gliding);
        phases
    }
}
