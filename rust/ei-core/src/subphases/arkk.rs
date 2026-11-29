//! Arkk (Shattered Observatory).

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, SubPhase};

impl Fight<'_> {
    /// Arkk: the phases between his determinations, the mini bosses, and the phases of the solar
    /// blooms (`blooms` are the (first, last, end) times of the bloom agents).
    pub(super) fn arkk(&self, main: usize, blooms: &[(i64, i64, i64)]) -> Vec<SubPhase> {
        let end = self.duration;
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        let mut phases = self.by_invuln(&[skill::DETERMINED762], main, false, true, (0, end));
        for phase in &mut phases {
            self.add_target(phase, main);
        }
        // the mini bosses
        for kind in [species::ARCHDIVINER, species::ELITE_BRAZEN_GLADIATOR] {
            let Some(boss) = self
                .targets
                .iter()
                .find(|t| t.species == kind && (0..=end).contains(&t.first))
            else {
                continue;
            };
            let mut phase = new(boss.first.max(0), boss.last.min(self.kept.log_end_time));
            self.add_targets_of(&mut phase, &[kind]);
            self.fit(&mut phase);
            phases.push(phase);
        }
        // the blooms: agents that appear at about the same time make one phase
        let mut bloom_phases: Vec<SubPhase> = Vec::new();
        for &(first, last, _) in blooms.iter().filter(|b| (0..=end).contains(&b.0)) {
            if let Some(phase) = bloom_phases
                .iter_mut()
                .find(|p| (p.start - first).abs() < 100)
            {
                phase.start = phase.start.min(first);
                phase.end = phase.end.max(last);
            } else {
                bloom_phases.push(new(first, last));
            }
        }
        let losses = self.buff_times_on(&self.targets[main], skill::DETERMINED762, false);
        for phase in &mut bloom_phases {
            let loss = losses.iter().copied().find(|&t| t > phase.start);
            phase.end = phase
                .end
                .min(loss.unwrap_or(self.kept.log_end_time - self.offset));
            self.add_target(phase, main);
        }
        phases.extend(bloom_phases);
        // the anomalies are secondary targets of every phase
        for phase in &mut phases {
            self.add_targets_of(phase, &[species::TEMPORAL_ANOMALY_ARKK]);
        }
        phases
    }
}
