//! Kaineng Overlook: Minister Li and the five bosses that split off.

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, SERVER_DELAY, SubPhase, sc};

impl Fight<'_> {
    /// `KainengOverlook.GetDamagedOrDefaultTarget`: the first target of the species that a player hit
    /// during the fight, else the last one.
    fn damaged_or_last(&self, species_id: i32, players: &[u64]) -> Option<usize> {
        let candidates: Vec<usize> = (0..self.targets.len())
            .filter(|&i| {
                let t = &self.targets[i];
                t.species == species_id && t.last.min(self.duration) - t.first.max(0) > 0
            })
            .collect();
        candidates
            .iter()
            .copied()
            .find(|&i| {
                self.first_player_hit(&self.targets[i], i64::MIN, players)
                    .is_some()
            })
            .or_else(|| candidates.last().copied())
    }

    /// `KainengOverlook.AddSplitPhase`: the split phase of the targets starts when the first of them
    /// enters combat and ends with the next end of Li's determination. Returns the end, or the
    /// offset if there is no such phase.
    fn kaineng_split(
        &self,
        phases: &mut Vec<SubPhase>,
        targets: &[Option<usize>],
        li: usize,
        start_offset: i64,
    ) -> i64 {
        let Some(targets) = targets.iter().copied().collect::<Option<Vec<usize>>>() else {
            return start_offset;
        };
        let enter = targets
            .iter()
            .filter_map(|&t| {
                self.of_target(&self.targets[t], &[sc::ENTER_COMBAT])
                    .map(|e| e.time - self.offset)
                    .find(|&time| time >= start_offset)
            })
            .min();
        let Some(enter) = enter else {
            return start_offset;
        };
        let end = self
            .buff_times_on(&self.targets[li], skill::DETERMINED762, false)
            .into_iter()
            .find(|&time| time > enter)
            .unwrap_or(self.duration);
        let mut phase = SubPhase {
            start: enter,
            end,
            targets: Vec::new(),
        };
        for t in targets {
            self.add_target(&mut phase, t);
        }
        phases.push(phase);
        end
    }

    /// Minister Li: the phases of her determination and the two split phases.
    pub(super) fn minister_li(&self, main: usize, players: &[u64]) -> Vec<SubPhase> {
        let cm = self.targets[main].species == species::MINISTER_LI_CM;
        let pick = |normal: i32, challenge: i32| {
            self.damaged_or_last(if cm { challenge } else { normal }, players)
        };
        let enforcer = pick(species::THE_ENFORCER, species::THE_ENFORCER_CM);
        let mindblade = pick(species::THE_MINDBLADE, species::THE_MINDBLADE_CM);
        let mech_rider = pick(species::THE_MECH_RIDER, species::THE_MECH_RIDER_CM);
        let sniper = pick(species::THE_SNIPER, species::THE_SNIPER_CM);
        let ritualist = pick(species::THE_RITUALIST, species::THE_RITUALIST_CM);
        let mut sub = self.by_invuln(
            &[skill::DETERMINED762],
            main,
            false,
            true,
            (0, self.duration),
        );
        for phase in &mut sub {
            self.add_target(phase, main);
        }
        let last_aware = self.targets[main].last;
        let mut phases: Vec<SubPhase> = sub
            .iter()
            .filter(|p| i64::midpoint(p.end, p.start) <= last_aware + SERVER_DELAY)
            .cloned()
            .collect();
        let offset = sub.first().map_or(last_aware, |p| p.end);
        let offset =
            self.kaineng_split(&mut phases, &[enforcer, mindblade, ritualist], main, offset);
        self.kaineng_split(&mut phases, &[mech_rider, sniper], main, offset);
        phases
    }
}
