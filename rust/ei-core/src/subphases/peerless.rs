//! Qadim the Peerless.

use ei_data::skill_ids as skill;

use super::{Fight, SubPhase, sc};

impl Fight<'_> {
    /// Qadim the Peerless: the main phases run from a push (Force of Retaliation) to the next magma
    /// drop or rush to a pylon, the intermissions from there to the teleport to the middle.
    pub(super) fn peerless_qadim(&self, main: usize) -> Vec<SubPhase> {
        let end = self.duration;
        let target = &self.targets[main];
        let casts_of = |id: i64| -> Vec<i64> {
            self.cast_spans(target, &[id])
                .into_iter()
                .map(|c| c.start)
                .collect()
        };
        let mut starts: Vec<i64> = Vec::new();
        let mut ends: Vec<i64> = Vec::new();
        for time in self
            .kept
            .events
            .iter()
            .filter(|e| {
                matches!(e.state_change, sc::BUFF_APPLY | sc::BUFF_INITIAL)
                    && i64::from(e.skill_id) == skill::MAGMA_DROP
            })
            .map(|e| e.time - self.offset)
            .filter(|t| (0..=end).contains(t))
        {
            if ends.last().is_none_or(|&last| (last - time).abs() > 1000) {
                ends.push(time);
            }
        }
        let pushes = casts_of(skill::FORCE_OF_RETALIATION_CAST);
        if let Some(&first) = pushes.first() {
            starts.push(first);
            for &drop in &ends {
                let Some(&push) = pushes.iter().find(|&&t| t >= drop) else {
                    break;
                };
                starts.push(push);
            }
        }
        // the rush to a pylon
        ends.extend(casts_of(skill::BATTERING_BLITZ));
        ends.push(end);
        // the teleport to the middle after the destruction of a pylon
        starts.extend(casts_of(skill::PEERLESS_QADIM_TP_CENTER));
        let mut phases: Vec<SubPhase> = Vec::new();
        // there should be at least as many ends as starts
        if ends.len() < starts.len() {
            return phases;
        }
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        for (&start, &stop) in starts.iter().zip(&ends) {
            phases.push(new(start, stop));
        }
        // an intermission that never finished gets the end of the fight
        if ends.len() == starts.len() + 1 {
            starts.push(end);
        }
        if ends.len() == starts.len() {
            for i in 0..ends.len() - 1 {
                phases.push(new(ends[i].max(0), starts[i + 1].min(end)));
            }
        }
        for phase in &mut phases {
            self.add_target(phase, main);
        }
        phases
    }
}
