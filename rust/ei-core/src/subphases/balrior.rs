//! Mount Balrior: Greer, the Blightbringer, and the challenge mode of Decima.

use ei_data::skill_ids as skill;
use ei_data::species_ids::target_id as species;

use super::{Fight, SERVER_DELAY, SubPhase, sc};

impl Fight<'_> {
    /// `GetSubPhasesByCast`: the phases between and during the animated casts of skills of a target.
    pub(super) fn by_cast(
        &self,
        skill_ids: &[i64],
        main: usize,
        add_skip: bool,
        main_between: bool,
        (start, end): (i64, i64),
        merge: i64,
    ) -> Vec<SubPhase> {
        let all = self.cast_spans(&self.targets[main], &[]);
        let invuls: Vec<&super::CastSpan> = all
            .iter()
            .filter(|c| skill_ids.contains(&c.skill))
            .collect();
        let mut phases: Vec<SubPhase> = Vec::new();
        let mut push = |s: i64, e: i64| {
            phases.push(SubPhase {
                start: s,
                end: e,
                targets: Vec::new(),
            });
        };
        let mut last = start;
        let mut i = 0;
        while i < invuls.len() {
            let mut c = invuls[i];
            let start_time = c.start.max(start);
            if merge > 0 {
                while i + 1 < invuls.len() && invuls[i + 1].start < c.end + merge {
                    c = invuls[i + 1];
                    i += 1;
                }
            }
            let mut end_time = c.end;
            if c.unknown && !all.iter().any(|x| x.start >= end_time) {
                end_time = end;
            }
            end_time = end_time.min(end);
            if main_between {
                push(last, start_time);
                if add_skip {
                    push(start_time, end_time);
                }
            } else {
                if add_skip {
                    push(last, start_time);
                }
                push(start_time, end_time);
            }
            last = end_time;
            i += 1;
        }
        if main_between || add_skip {
            push(last, end);
        }
        phases.retain(|p| p.end - p.start > 100);
        phases
    }

    /// Greer, Gree and Reeg (and Ereg in the challenge mode): main phases and splits around the
    /// invulnerable barrier, the damage immunity phases in between and the phases below 20%.
    #[allow(clippy::too_many_lines)] // one function per `ComputePhases` of the logic
    pub(super) fn greer(&self, main: usize) -> Vec<SubPhase> {
        let end = self.duration;
        let of_species = |ids: &[i32]| -> Vec<usize> {
            (0..self.targets.len())
                .filter(|&i| ids.contains(&self.targets[i].species))
                .collect()
        };
        let titans = of_species(&[species::GREE, species::REEG]);
        let ereg = of_species(&[species::EREG]);
        let protos = of_species(&[species::PROTO_GREERLING]);
        let main_titans = |phase: &mut SubPhase| {
            self.add_target(phase, main);
            for &t in titans.iter().chain(&ereg) {
                self.add_target(phase, t);
            }
        };
        // the shield bubbles: main phases (odd) and splits (even)
        let mut phases: Vec<(SubPhase, bool)> = Vec::new();
        for (i, mut phase) in self
            .by_cast(
                &[skill::INVULNERABLE_BARRIER],
                main,
                true,
                true,
                (0, end),
                3000,
            )
            .into_iter()
            .enumerate()
        {
            if (i + 1) % 2 == 0 {
                for &t in titans.iter().chain(&[main]).chain(&ereg) {
                    self.add_target(&mut phase, t);
                }
                phases.push((phase, false));
            } else {
                main_titans(&mut phase);
                phases.push((phase, true));
            }
        }
        // the damage immunity phases in between
        for mut immune in self.by_invuln(
            &[skill::DAMAGE_IMMUNITY1, skill::DAMAGE_IMMUNITY2],
            main,
            false,
            true,
            (0, end),
        ) {
            let current = phases
                .iter()
                .rev()
                .find(|(p, is_main)| *is_main && p.start <= immune.start)
                .map(|(p, _)| (p.start, p.end));
            let Some((_, current_end)) = current else {
                continue;
            };
            if current_end > immune.end {
                main_titans(&mut immune);
                phases.push((immune, false));
            } else {
                let mut before = SubPhase {
                    start: immune.start,
                    end: current_end,
                    targets: Vec::new(),
                };
                main_titans(&mut before);
                phases.push((before, false));
                let next = phases
                    .iter()
                    .find(|(p, is_main)| *is_main && p.start >= immune.start)
                    .map(|(p, _)| p.start);
                if let Some(next) = next {
                    let mut after = SubPhase {
                        start: next,
                        end: immune.end,
                        targets: Vec::new(),
                    };
                    main_titans(&mut after);
                    phases.push((after, false));
                }
            }
        }
        // the enrage: Greer gets the damage immunity again, which is no phase
        if let Some((last, _)) = phases.last() {
            let last_start = last.start;
            let enraging = self
                .kept
                .events
                .iter()
                .filter(|e| {
                    e.state_change == sc::ANIMATION_START
                        && i64::from(e.skill_id) == skill::THE_WORLD_ENDS_IN_DECAY
                })
                .map(|e| e.time - self.offset)
                .any(|t| last_start >= t && t >= 0);
            if enraging {
                phases.pop();
            }
        }
        // the challenge mode below 20%
        if self.challenge && self.gains_buff(&self.targets[main], skill::DAMAGE_IMMUNITY3) {
            let finals = self.by_invuln(&[skill::DAMAGE_IMMUNITY3], main, true, true, (0, end));
            let final_hp = phases.last().map(|(p, _)| (p.start, p.end));
            if let (Some((final_start, final_end)), Some(first)) = (final_hp, finals.first()) {
                let mut p = first.clone();
                p.start = final_start;
                main_titans(&mut p);
                phases.push((p, false));
                for (i, mut phase) in finals.iter().cloned().enumerate().skip(1) {
                    if i % 2 == 1 {
                        for &t in &protos {
                            self.add_target(&mut phase, t);
                        }
                    } else {
                        main_titans(&mut phase);
                    }
                    phase.end = phase.end.min(final_end);
                    phases.push((phase, false));
                }
            }
        }
        phases.into_iter().map(|(p, _)| p).collect()
    }

    /// Decima in the challenge mode: the shield phases, the boulders, and the final phases after
    /// the seismic jumps.
    #[allow(clippy::too_many_lines)] // one function per `ComputePhases` of the logic
    pub(super) fn decima_cm(&self, main: usize) -> Vec<SubPhase> {
        let end = self.duration;
        let decima = &self.targets[main];
        let mut phases = self.by_invuln(&[skill::NOVA_SHIELD_CM], main, true, true, (0, end));
        let count = phases.len();
        let armor = self.buff_present_segments(decima, skill::FRACTURED_ARMOR_CM);
        for i in 0..count {
            if (i + 1) % 2 == 0 {
                if i + 1 < count {
                    let next_start = phases[i + 1].start + SERVER_DELAY;
                    if let Some(&(_, armor_end)) =
                        armor.iter().find(|s| s.0 <= next_start && next_start < s.1)
                    {
                        phases[i].end = armor_end;
                        phases[i + 1].start = armor_end;
                    }
                }
                // she gets the nova shield while she enrages, which is no phase
                if self.stacks_at(decima, skill::CHARGE_DECIMA, phases[i].start + SERVER_DELAY) < 10
                {
                    let mut phase = phases[i].clone();
                    self.add_target(&mut phase, main);
                    phases[i] = phase;
                }
            } else {
                let mut phase = phases[i].clone();
                self.add_target(&mut phase, main);
                phases[i] = phase;
            }
        }
        let mains: Vec<(i64, i64)> = phases
            .iter()
            .enumerate()
            .filter(|(i, _)| (i + 1) % 2 == 1)
            .map(|(_, p)| (p.start, p.end))
            .collect();
        let mut boulders: Vec<usize> = (0..self.targets.len())
            .filter(|&i| {
                let t = &self.targets[i];
                t.species == species::TRANSCENDENT_BOULDER && (0..=end).contains(&t.first)
            })
            .collect();
        boulders.sort_by_key(|&i| self.targets[i].first);
        let boulder_alive = |t: &super::Target, from: i64, to: i64| t.first <= to && t.last >= from;
        // the jump to the final phases, when no boulder is around
        let jump = self
            .buff_times_on(decima, skill::SEISMIC_REPOSITION_INVUL, true)
            .into_iter()
            .find(|&time| {
                !boulders
                    .iter()
                    .any(|&b| boulder_alive(&self.targets[b], time - 5000, time + 1000))
                    && (0..=end).contains(&time)
            });
        let mut extra: Vec<SubPhase> = Vec::new();
        if let (Some(jump), Some(&(p3_start, p3_end))) = (jump, mains.last()) {
            let mut pre = SubPhase {
                start: p3_start,
                end: jump,
                targets: Vec::new(),
            };
            self.add_target(&mut pre, main);
            extra.push(pre);
            let after = self
                .buff_times_on(decima, skill::SEISMIC_REPOSITION_INVUL, false)
                .into_iter()
                .find(|&time| time >= jump && (0..=end).contains(&time));
            if let Some(after) = after {
                let mut fin = SubPhase {
                    start: after,
                    end: p3_end,
                    targets: Vec::new(),
                };
                self.add_target(&mut fin, main);
                extra.push(fin);
            }
        }
        let second = boulders.get(2..).unwrap_or_default();
        for group in [
            &boulders[..boulders.len().min(2)],
            &second[..second.len().min(2)],
        ] {
            if group.is_empty() {
                break;
            }
            let mut start = i64::MAX;
            let mut stop = i64::MIN;
            for &b in group {
                let t = &self.targets[b];
                start = start.min(t.first);
                let dead = self
                    .of_target(t, &[sc::CHANGE_DEAD])
                    .map(|e| e.time - self.offset)
                    .next();
                stop = stop.max(dead.unwrap_or(t.last));
            }
            let mut boulder = SubPhase {
                start,
                end: stop,
                targets: Vec::new(),
            };
            for &b in group {
                self.add_target(&mut boulder, b);
            }
            self.add_target(&mut boulder, main);
            let Some(&(main_start, main_end)) =
                mains.iter().find(|m| m.1.min(stop) - m.0.max(start) > 0)
            else {
                continue;
            };
            let mut pre = SubPhase {
                start: main_start,
                end: start,
                targets: Vec::new(),
            };
            self.add_target(&mut pre, main);
            let mut post = SubPhase {
                start: stop,
                end: main_end,
                targets: Vec::new(),
            };
            self.add_target(&mut post, main);
            extra.extend([boulder, pre, post]);
        }
        phases.extend(extra);
        phases
    }
}
