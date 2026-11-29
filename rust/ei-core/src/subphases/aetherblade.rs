//! Aetherblade Hideout: Captain Mai Trin and the echo of Scarlet Briar.

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, SERVER_DELAY, SubPhase, sc};

/// An agent of a trash species as (first, last, end).
pub type Lifetime = (i64, i64, i64);

/// What the phases of the Aetherblade Hideout need from the trash mobs.
#[derive(Debug, Clone, Default)]
pub struct AetherbladeTrash {
    /// The scarlet phantoms.
    pub phantoms: Vec<Lifetime>,
    /// The beams of the puzzle phantoms.
    pub beams: Vec<Lifetime>,
}

impl Fight<'_> {
    /// The targets of some species.
    fn of_species(&self, ids: &[i32]) -> Vec<usize> {
        (0..self.targets.len())
            .filter(|&i| ids.contains(&self.targets[i].species))
            .collect()
    }

    /// Mai Trin: her own phases between her untargetable times, the splits with the elite phantoms
    /// and the random untargetable time of the phantoms, then the echo with its puzzle.
    #[allow(clippy::too_many_lines)] // one function per `GetPhases` of the logic
    pub(super) fn aetherblade(&self, main: usize, trash: &AetherbladeTrash) -> Vec<SubPhase> {
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        let mai_trin = &self.targets[main];
        // the log has the echo of its mode only
        let echo = self.of_species(&[
            species::ECHO_OF_SCARLET_BRIAR_CM,
            species::ECHO_OF_SCARLET_BRIAR_NM,
        ]);
        let elite_hp =
            self.of_species(&[species::SCARLET_PHANTOM_HP, species::SCARLET_PHANTOM_HPCM]);
        let elite = self.of_species(&[
            species::SCARLET_PHANTOM_HP,
            species::SCARLET_PHANTOM_HPCM,
            species::SCARLET_PHANTOM_BREAKBAR,
        ]);
        let mut phases = Vec::new();
        let hurt = self.kept.events.iter().any(|e| {
            e.state_change == sc::COMBAT
                && e.dst_agent != 0
                && mai_trin.addresses.contains(&self.redirect(e.dst_agent))
        });
        let last_health = self
            .of_target(mai_trin, &[sc::HEALTH_UPDATE])
            .map(|e| e.time - self.offset)
            .last();
        if let (true, Some(mai_end)) = (hurt, last_health) {
            let start = self
                .buff_times_on(mai_trin, skill::DETERMINED895, false)
                .into_iter()
                .find(|&t| t > 0)
                .unwrap_or(0);
            let elite_aware: Vec<(i64, i64)> = elite
                .iter()
                .map(|&i| (self.targets[i].first, self.targets[i].last))
                .collect();
            let phantoms: Vec<Lifetime> = trash
                .phantoms
                .iter()
                .copied()
                .filter(|p| p.1 < mai_end && !elite_aware.iter().any(|e| !(p.1 < e.0 || e.1 < p.0)))
                .collect();
            let around = |s: i64, e: i64| {
                phantoms.iter().any(|p| p.0 < s) && phantoms.iter().any(|p| p.1 > e)
            };
            let mut whole = new(0, mai_end);
            self.add_target(&mut whole, main);
            for &t in &elite_hp {
                self.add_target(&mut whole, t);
            }
            phases.push(whole);
            let mut random: Option<(i64, i64)> = None;
            let mut note = |s: i64, e: i64| {
                random = Some(random.map_or((s, e), |r| (r.0.min(s), r.1.max(e))));
            };
            for (i, mut phase) in self
                .by_invuln_filtered(
                    &[skill::UNTARGETABLE],
                    main,
                    true,
                    true,
                    (start, mai_end),
                    (false, SERVER_DELAY),
                )
                .into_iter()
                .enumerate()
            {
                if i % 2 == 0 {
                    // a main phase; those with phantoms around are the random untargetable time
                    self.add_target(&mut phase, main);
                    if around(phase.start, phase.end) {
                        note(phase.start, phase.end);
                    } else {
                        phases.push(phase);
                    }
                } else {
                    for &t in &elite {
                        self.add_target(&mut phase, t);
                    }
                    if !phase.targets.is_empty() {
                        phases.push(phase);
                    } else if around(phase.start, phase.end) {
                        note(phase.start, phase.end);
                    }
                }
            }
            if let Some((s, e)) = random {
                let mut phase = new(s, e);
                self.add_target(&mut phase, main);
                phases.push(phase);
            }
        }
        if let Some(&echo) = echo.first() {
            self.echo_phases(echo, &elite, &elite_hp, trash, &mut phases);
        }
        phases
    }

    /// The echo of Scarlet Briar: its own phases between its untargetable times, with the puzzle.
    fn echo_phases(
        &self,
        echo: usize,
        elite: &[usize],
        elite_hp: &[usize],
        trash: &AetherbladeTrash,
        phases: &mut Vec<SubPhase>,
    ) {
        let end = self.duration;
        let new = |start: i64, stop: i64| SubPhase {
            start,
            end: stop,
            targets: Vec::new(),
        };
        let start = self.targets[echo].first + 10_000;
        let mut whole = new(start, end);
        self.add_target(&mut whole, echo);
        for &t in elite_hp {
            self.add_target(&mut whole, t);
        }
        phases.push(whole);
        let bombs = self.of_species(&[species::FERROUS_BOMB]);
        let detonations: Vec<i64> = crate::mechanics::effect_records(self.kept)
            .into_iter()
            .filter(|e| {
                e.guid == ei_data::effect_guids::AETHERBLADE_HIDEOUT_PUZZLE_CIRCLES_DETONATION
            })
            .map(|e| e.time - self.offset)
            .collect();
        let echo_phases = self.by_invuln(&[skill::UNTARGETABLE], echo, true, true, (start, end));
        for (i, mut phase) in echo_phases.into_iter().enumerate() {
            if i % 2 == 0 {
                self.add_target(&mut phase, echo);
                let beams: Vec<Lifetime> = trash
                    .beams
                    .iter()
                    .copied()
                    .filter(|b| phase.end.min(b.1) - phase.start.max(b.0) > 0)
                    .collect();
                if let Some(pre_end) = beams.iter().map(|b| b.0).min() {
                    let mut pre = new(phase.start, pre_end);
                    self.add_target(&mut pre, echo);
                    phases.push(pre);
                    let puzzle_end = if let Some(&hit) = detonations
                        .iter()
                        .find(|&&t| (phase.start..=phase.end).contains(&t))
                    {
                        let mut post = new(hit, phase.end);
                        self.add_target(&mut post, echo);
                        phases.push(post);
                        hit
                    } else {
                        phase.end
                    };
                    let mut puzzle = new(pre_end, puzzle_end);
                    for &b in &bombs {
                        self.add_target(&mut puzzle, b);
                    }
                    phases.push(puzzle);
                }
            } else {
                for &t in elite {
                    self.add_target(&mut phase, t);
                }
            }
            phases.push(phase);
        }
    }
}
