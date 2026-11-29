//! Xunlai Jade Junkyard: Ankka.

use ei_data::skill_ids as skill;

use super::{Fight, SubPhase};

impl Fight<'_> {
    /// Ankka: the health phases and transitions (platform changes), the damage phases (her
    /// determination, cut to the health phase) and the necrotic rituals.
    pub(super) fn ankka(&self, main: usize) -> Vec<SubPhase> {
        let end = self.duration;
        let mut phases = self.by_invuln(
            &[skill::ANKKA_PLATEFORM_CHANGING],
            main,
            true,
            true,
            (0, end),
        );
        for phase in &mut phases {
            self.add_target(phase, main);
        }
        let health_phases = phases.clone();
        for mut dps in self.by_invuln(&[skill::DETERMINED895], main, false, true, (0, end)) {
            self.add_target(&mut dps, main);
            // the buffs differ between the two kinds of phases: put the damage phase inside
            if let Some(current) = health_phases
                .iter()
                .find(|p| p.end.min(dps.end) - p.start.max(dps.start) > 0)
            {
                dps.start = dps.start.max(current.start);
                dps.end = dps.end.min(current.end);
            }
            phases.push(dps);
        }
        for (i, mut ritual) in self
            .by_invuln(&[skill::NECROTIC_RITUAL], main, true, true, (0, end))
            .into_iter()
            .enumerate()
        {
            if i % 2 != 0 {
                self.add_target(&mut ritual, main);
            }
            phases.push(ritual);
        }
        phases
    }
}
