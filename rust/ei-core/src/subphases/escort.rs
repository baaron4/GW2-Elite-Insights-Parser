//! Siege the Stronghold (escort): the wargs, `McLeod` and the radiant and crimson `McLeod`s.

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, SubPhase, sc};

impl Fight<'_> {
    /// `McLeod` the Silent: the pre event with the wargs, `McLeod` himself with his phases and splits,
    /// and the wargs that appear during his fight.
    pub(super) fn mcleod(&self, main: usize) -> Vec<SubPhase> {
        let mcleod = &self.targets[main];
        let wargs: Vec<usize> = (0..self.targets.len())
            .filter(|&i| self.targets[i].species == species::WARG_BLOODHOUND)
            .collect();
        let new = |start: i64, end: i64| SubPhase {
            start,
            end,
            targets: Vec::new(),
        };
        let mut phases = Vec::new();
        // the pre event
        let pre_end = mcleod.first;
        let mut pre = new(0, pre_end);
        for &w in wargs.iter().filter(|&&w| self.targets[w].first <= pre_end) {
            self.add_target(&mut pre, w);
        }
        if pre.targets.is_empty()
            && let Some(dummy) = self
                .targets
                .iter()
                .position(|t| t.species == species::DUMMY_TARGET)
        {
            self.add_target(&mut pre, dummy);
        }
        phases.push(pre);
        // McLeod
        let death = self
            .of_target(mcleod, &[sc::CHANGE_DEAD])
            .map(|e| e.time - self.offset)
            .last();
        let start = mcleod.first.max(0);
        let end = death.unwrap_or(mcleod.last).min(self.duration);
        let mut whole = new(start, end);
        self.add_target(&mut whole, main);
        phases.push(whole);
        for (i, mut phase) in self
            .by_invuln(&[skill::INVULNERABILITY757], main, true, true, (start, end))
            .into_iter()
            .enumerate()
        {
            if (i + 1) % 2 == 0 {
                self.add_targets_of(
                    &mut phase,
                    &[species::RADIANT_MC_LEOD, species::CRIMSON_MC_LEOD],
                );
                self.fit(&mut phase);
            } else {
                self.add_target(&mut phase, main);
            }
            phases.push(phase);
        }
        // the wargs during the fight
        let mut during = new(0, self.duration);
        for &w in wargs
            .iter()
            .filter(|&&w| (mcleod.first..=mcleod.last).contains(&self.targets[w].first))
        {
            self.add_target(&mut during, w);
        }
        if !during.targets.is_empty() {
            self.fit(&mut during);
            phases.push(during);
        }
        phases
    }
}
