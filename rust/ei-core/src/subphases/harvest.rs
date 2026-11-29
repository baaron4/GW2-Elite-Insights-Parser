//! Dragon's End Harvest Temple.

use ei_data::species_ids::target_id as species;

use super::{Fight, SubPhase, sc};
use crate::encounter::HarvestFacts;

/// Which of the phases of the Harvest Temple a phase is, where later code looks it up.
#[derive(Clone, Copy, PartialEq, Eq)]
enum Kind {
    Plain,
    SooWon,
    TimeCaster,
    Saltspray,
}

impl Fight<'_> {
    /// `PhaseData.OverrideEndTime`: the phase ends when its targets are gone.
    fn fit_end(&self, phase: &mut SubPhase) {
        if phase.targets.is_empty() {
            return;
        }
        let mut end = i64::MIN;
        for &index in &phase.targets {
            let target = &self.targets[index];
            let dead = self
                .of_target(target, &[sc::CHANGE_DEAD])
                .map(|e| e.time - self.offset)
                .next();
            end = end.max(dead.unwrap_or_else(|| {
                self.of_target(target, &[sc::DESPAWN])
                    .map(|e| e.time - self.offset)
                    .last()
                    .unwrap_or(target.last)
            }));
        }
        phase.end = phase.end.min(end).min(self.duration);
    }

    fn indices(&self, ids: &[i32]) -> Vec<usize> {
        (0..self.targets.len())
            .filter(|&i| ids.contains(&self.targets[i].species))
            .collect()
    }

    /// The Harvest Temple: a phase for each void dragon and each champion, the purifications (the
    /// hearts), the giants, and the two Soo-Won phases around his purification.
    #[allow(clippy::too_many_lines)] // one function per `GetPhases` of the logic
    pub(super) fn harvest_temple(&self, facts: &HarvestFacts) -> Vec<SubPhase> {
        let end = self.duration;
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        let killable = self.indices(&[species::KILLABLE_VOID_AMALGAMATE]);
        // (start, end, kind, target, belongs to the phase of Soo-Won)
        let mut planned: Vec<(i64, i64, Kind, usize, bool)> = Vec::new();
        let mut giants: Vec<usize> = Vec::new();
        for (index, target) in self.targets.iter().enumerate() {
            let stop = target.last.min(end);
            let start = target.first.max(0);
            match target.species {
                species::VOID_GIANT => giants.push(index),
                species::VOID_SALTSPRAY_DRAGON => {
                    planned.push((start, stop, Kind::Saltspray, index, false));
                }
                species::VOID_TIME_CASTER => {
                    planned.push((start, stop, Kind::TimeCaster, index, false));
                }
                species::VOID_OBLITERATOR
                | species::VOID_GOLIATH
                | species::THE_DRAGON_VOID_JORMAG
                | species::THE_DRAGON_VOID_KRALKATORRIK
                | species::THE_DRAGON_VOID_MORDREMOTH
                | species::THE_DRAGON_VOID_PRIMORDUS
                | species::THE_DRAGON_VOID_ZHAITAN => {
                    planned.push((start, stop, Kind::Plain, index, false));
                }
                species::THE_DRAGON_VOID_SOO_WON => {
                    let previous = killable.iter().copied().find(|&k| {
                        self.targets[k].first < start
                            && self.targets[k].first >= -super::SERVER_DELAY
                    });
                    let start = previous.map_or(start, |k| self.targets[k].first.max(0));
                    planned.push((start, stop, Kind::SooWon, index, previous.is_some()));
                }
                _ => {}
            }
        }
        let mut phases: Vec<(Kind, SubPhase)> = Vec::new();
        if !giants.is_empty() {
            let start = giants
                .iter()
                .map(|&g| self.targets[g].first)
                .min()
                .unwrap_or(end);
            let stop = giants
                .iter()
                .map(|&g| self.targets[g].last)
                .max()
                .unwrap_or(0);
            let mut phase = new(start, stop);
            for &g in &giants {
                self.add_target(&mut phase, g);
            }
            self.fit_end(&mut phase);
            phases.push((Kind::Plain, phase));
        }
        let non_blocking = self.indices(&[
            species::VOID_GOLIATH,
            species::VOID_OBLITERATOR,
            species::VOID_GIANT,
        ]);
        for &(start, stop, kind, target, had_previous) in &planned {
            let mut phase = new(start, stop);
            self.add_target(&mut phase, target);
            self.fit_end(&mut phase);
            for &n in &non_blocking {
                self.add_target(&mut phase, n);
            }
            phases.push((kind, phase));
            if kind == Kind::SooWon {
                let soo = &self.targets[target];
                let ons: Vec<(i64, i64)> = facts
                    .soo_won_targetable
                    .iter()
                    .copied()
                    .filter(|w| w.0 >= soo.first && w.0 <= soo.last)
                    .collect();
                let nothing_after = |at: i64| !killable.iter().any(|&k| self.targets[k].first > at);
                // no purification phase, so no sub phases
                if ons.is_empty() || (!had_previous && ons.len() == 1 && nothing_after(ons[0].0)) {
                    continue;
                }
                for &(on, off) in &ons {
                    let mut sub = new(on, off.min(end));
                    self.add_target(&mut sub, target);
                    self.fit_end(&mut sub);
                    for &n in &non_blocking {
                        self.add_target(&mut sub, n);
                    }
                    phases.push((Kind::Plain, sub));
                }
            }
        }
        // the purifications
        let purification_non_blocking =
            self.indices(&[species::VOID_TIME_CASTER, species::VOID_SALTSPRAY_DRAGON]);
        let amalgamates = self.indices(&[
            species::PUSHABLE_VOID_AMALGAMATE,
            species::KILLABLE_VOID_AMALGAMATE,
        ]);
        for amalgamate in amalgamates {
            let target = &self.targets[amalgamate];
            let mut phase = new(target.first.max(0), target.last);
            self.add_target(&mut phase, amalgamate);
            self.fit_end(&mut phase);
            for &n in &purification_non_blocking {
                self.add_target(&mut phase, n);
            }
            if target.species == species::PUSHABLE_VOID_AMALGAMATE {
                let has = |id: i32| phase.targets.iter().any(|&t| self.targets[t].species == id);
                let adjusted = if has(species::VOID_TIME_CASTER) {
                    Some(Kind::TimeCaster)
                } else if has(species::VOID_SALTSPRAY_DRAGON) {
                    Some(Kind::Saltspray)
                } else {
                    None
                };
                if let Some(kind) = adjusted
                    && let Some((_, other)) = phases.iter_mut().find(|p| p.0 == kind)
                {
                    other.start = other.start.max(phase.start);
                    other.end = other.end.min(phase.end);
                }
            } else if let Some((_, soo)) = phases.iter_mut().find(|p| p.0 == Kind::SooWon)
                && !soo.targets.contains(&amalgamate)
            {
                soo.targets.push(amalgamate);
            }
            phases.push((Kind::Plain, phase));
        }
        phases.into_iter().map(|(_, p)| p).collect()
    }
}
