//! Compares the JSON of the Rust core with the C# reference JSON, field by field, for every log
//! of the corpus manifest.
//!
//! ```text
//! ei-parity --corpus <root> --manifest <corpus-manifest.tsv> --reference <dir> --content <dir>
//! ```
//!
//! `<dir>` holds `<TargetId>_<File>.json` as written by `GW2EIParserReference`. Exit code 0 if
//! every compared field of every log matches.

mod buffs;
mod damage;
mod offset;

use std::collections::BTreeMap;
use std::error::Error;
use std::path::{Path, PathBuf};
use std::process::ExitCode;

use ei_core::api::Api;
use ei_core::pipeline::{analyze, to_json};
use evtc_ingest::read_log;
use serde_json::Value;

/// Fields of the Rust JSON that exist under the same name in the C# JSON.
const SHARED_FIELDS: &[&str] = &[
    "arcVersion",
    "arcRevision",
    "triggerID",
    "isInstanceLog",
    "mapID",
    "gW2Build",
    "language",
    "languageID",
    "fractalScale",
    "region",
];

fn main() -> ExitCode {
    match run() {
        Ok(true) => ExitCode::SUCCESS,
        Ok(false) => ExitCode::from(1),
        Err(e) => {
            eprintln!("error: {e}");
            ExitCode::from(2)
        }
    }
}

#[allow(clippy::struct_excessive_bools)]
struct Options {
    corpus: PathBuf,
    manifest: PathBuf,
    reference: PathBuf,
    content: Option<PathBuf>,
    verbose: bool,
    buffs: bool,
    damage: bool,
    offsets: bool,
    bench: bool,
}

fn options() -> Result<Options, Box<dyn Error>> {
    let (mut corpus, mut manifest, mut reference, mut content) = (None, None, None, None);
    let mut verbose = false;
    let mut with_buffs = false;
    let mut with_damage = false;
    let mut with_offsets = false;
    let mut with_bench = false;
    let mut args = std::env::args().skip(1);
    while let Some(arg) = args.next() {
        if arg == "--bench" {
            with_bench = true;
            continue;
        }
        if arg == "--offsets" {
            with_offsets = true;
            continue;
        }
        if arg == "--damage" {
            with_damage = true;
            continue;
        }
        if arg == "--buffs" {
            with_buffs = true;
            continue;
        }
        if arg == "--verbose" {
            verbose = true;
            continue;
        }
        let value = PathBuf::from(
            args.next()
                .ok_or_else(|| format!("missing value for {arg}"))?,
        );
        match arg.as_str() {
            "--corpus" => corpus = Some(value),
            "--manifest" => manifest = Some(value),
            "--reference" => reference = Some(value),
            "--content" => content = Some(value),
            _ => return Err(format!("unknown argument {arg}").into()),
        }
    }
    Ok(Options {
        corpus: corpus.ok_or("--corpus is required")?,
        manifest: manifest.ok_or("--manifest is required")?,
        reference: reference.ok_or("--reference is required")?,
        content,
        verbose,
        buffs: with_buffs,
        damage: with_damage,
        offsets: with_offsets,
        bench: with_bench,
    })
}

/// Counts and a few examples of the logs a field differs in.
#[derive(Default)]
struct FieldStats {
    compared: usize,
    mismatches: usize,
    examples: Vec<String>,
}

/// Times what the core computes per log: metadata, buffs, damage and the encounter timing.
fn bench(opts: &Options, api: &Api, manifest: &[Entry]) {
    use std::time::Instant;
    let mut times: Vec<f64> = Vec::new();
    // seconds in: metadata, buffs, damage and statistics, encounter timing
    let mut parts = [0.0f64; 4];
    for entry in manifest {
        let path = opts.corpus.join(&entry.folder).join(&entry.file);
        let Ok(data) = read_log(&path) else {
            continue;
        };
        let start = Instant::now();
        let _ = analyze(&data, api);
        parts[0] += start.elapsed().as_secs_f64();
        let t = Instant::now();
        let _ = ei_core::pipeline::analyze_buffs(&data, api, None);
        parts[1] += t.elapsed().as_secs_f64();
        let t = Instant::now();
        let _ = ei_core::pipeline::analyze_damage(&data, api, None);
        parts[2] += t.elapsed().as_secs_f64();
        let t = Instant::now();
        let _ = ei_core::pipeline::analyze_offset(&data);
        parts[3] += t.elapsed().as_secs_f64();
        times.push(start.elapsed().as_secs_f64() * 1000.0);
    }
    println!(
        "bench parts: metadata {:.1} s, buffs {:.1} s, damage and statistics {:.1} s, encounter {:.1} s",
        parts[0], parts[1], parts[2], parts[3]
    );
    times.sort_by(f64::total_cmp);
    let sum: f64 = times.iter().sum();
    let at = |percent: usize| times[(times.len() - 1) * percent / 100];
    println!(
        "bench: {} logs, sum {:.1} s, median {:.0} ms, p90 {:.0} ms, max {:.0} ms",
        times.len(),
        sum / 1000.0,
        at(50),
        at(90),
        at(100)
    );
}

#[allow(clippy::too_many_lines)]
fn run() -> Result<bool, Box<dyn Error>> {
    let opts = options()?;
    let api = match opts.content.as_deref() {
        Some(dir) => Api::load(dir)?,
        None => Api::default(),
    };
    let manifest = read_manifest(&opts.manifest)?;
    if opts.bench {
        bench(&opts, &api, &manifest);
        return Ok(true);
    }

    let mut stats: BTreeMap<String, FieldStats> = BTreeMap::new();
    let mut failed_logs = 0usize;
    let mut compared_logs = 0usize;
    let mut buff_stats: BTreeMap<i64, buffs::BuffStats> = BTreeMap::new();
    let mut buff_failed = 0usize;
    let mut damage_stats: BTreeMap<&'static str, damage::DamageStats> = BTreeMap::new();
    let mut damage_failed = 0usize;
    let mut offset_stats: BTreeMap<String, offset::OffsetStats> = BTreeMap::new();
    let mut buff_extra: BTreeMap<i64, buffs::BuffStats> = BTreeMap::new();

    for entry in &manifest {
        let log_path = opts.corpus.join(&entry.folder).join(&entry.file);
        let ref_path = opts
            .reference
            .join(format!("{}_{}.json", entry.target, entry.file));
        let label = format!("{} {}", entry.folder, entry.file);

        let data = read_log(&log_path).map_err(|e| e.to_string());
        let ours = match data
            .as_ref()
            .map_err(Clone::clone)
            .and_then(|d| analyze(d, &api).map_err(|e| e.to_string()))
        {
            Ok(a) => to_json(&a),
            Err(e) => {
                println!("FAIL {label}: {e}");
                failed_logs += 1;
                continue;
            }
        };
        let reference: Value = serde_json::from_slice(&std::fs::read(&ref_path)?)
            .map_err(|e| format!("{}: {e}", ref_path.display()))?;
        compared_logs += 1;
        if opts.buffs
            && let Ok(d) = &data
            && let Err(e) = buffs::compare_log(
                d,
                &api,
                &reference,
                &label,
                &mut buff_stats,
                &mut buff_extra,
            )
        {
            println!("BUFF FAIL {label}: {e}");
            buff_failed += 1;
        }

        if opts.offsets
            && let Ok(d) = &data
            && let Err(e) =
                offset::compare_log(d, &reference, &entry.folder, &label, &mut offset_stats)
        {
            println!("OFFSET FAIL {label}: {e}");
        }
        if opts.damage
            && let Ok(d) = &data
            && let Err(e) = damage::compare_log(d, &api, &reference, &label, &mut damage_stats)
        {
            println!("DAMAGE FAIL {label}: {e}");
            damage_failed += 1;
        }

        for field in SHARED_FIELDS {
            record(
                &mut stats,
                field,
                &label,
                ours.get(*field),
                reference.get(*field),
            );
        }
        compare_players(&mut stats, &label, &ours, &reference);
        for (ours_key, reference_key) in [
            ("coreLogStartUnix", "timeStartStd"),
            ("coreLogEndUnix", "timeEndStd"),
        ] {
            let expected = reference
                .get(reference_key)
                .and_then(Value::as_str)
                .and_then(unix_from_std_time);
            let expected = expected.map(Value::from);
            record(
                &mut stats,
                ours_key,
                &label,
                ours.get(ours_key),
                expected.as_ref(),
            );
        }
    }

    let mut all_match = failed_logs == 0;
    println!(
        "{compared_logs}/{} logs compared, {failed_logs} failed to analyse",
        manifest.len()
    );
    for (field, s) in &stats {
        println!(
            "{field:<18} {:>4} compared, {:>4} mismatches",
            s.compared, s.mismatches
        );
        if s.mismatches > 0 {
            all_match = false;
            for example in s.examples.iter().take(if opts.verbose { 50 } else { 3 }) {
                println!("    {example}");
            }
        }
    }
    if opts.offsets {
        let logs: usize = offset_stats.values().map(|s| s.logs).sum();
        let offsets: usize = offset_stats.values().map(|s| s.offset_ok).sum();
        let durations: usize = offset_stats.values().map(|s| s.duration_ok).sum();
        println!("encounter offsets: {offsets}/{logs} identical, durations {durations}/{logs}");
        for (folder, s) in &offset_stats {
            if s.offset_ok != s.logs || s.duration_ok != s.logs {
                println!(
                    "  {folder}: offset {}/{}, duration {}/{}",
                    s.offset_ok, s.logs, s.duration_ok, s.logs
                );
                for e in &s.examples {
                    println!("      {e}");
                }
            }
        }
        let targets: usize = offset_stats.values().map(|s| s.targets_ok).sum();
        println!("target lists: {targets}/{logs} identical");
        for (folder, s) in &offset_stats {
            if s.targets_ok != s.logs {
                println!("  {folder}: targets {}/{}", s.targets_ok, s.logs);
                for e in &s.target_examples {
                    println!("      {e}");
                }
            }
        }
        let breakbar: usize = offset_stats.values().map(|s| s.breakbar_ok).sum();
        let breakbar_compared: usize = offset_stats.values().map(|s| s.breakbar_compared).sum();
        println!("breakbar phases: {breakbar}/{breakbar_compared} logs identical");
        for (folder, s) in &offset_stats {
            if s.breakbar_ok != s.breakbar_compared {
                println!(
                    "  {folder}: breakbar phases {}/{}",
                    s.breakbar_ok, s.breakbar_compared
                );
                for e in &s.breakbar_examples {
                    println!("      {e}");
                }
            }
        }
        let sub: usize = offset_stats.values().map(|s| s.sub_ok).sum();
        let sub_compared: usize = offset_stats.values().map(|s| s.sub_compared).sum();
        println!("sub phases: {sub}/{sub_compared} logs identical");
        let loose: usize = offset_stats.values().map(|s| s.loose_ok).sum();
        let loose_compared: usize = offset_stats.values().map(|s| s.loose_compared).sum();
        println!(
            "sub phases (target list differs, times only): {loose}/{loose_compared} logs identical"
        );
        for (folder, s) in &offset_stats {
            if s.loose_ok != s.loose_compared {
                println!(
                    "  {folder}: loose sub phases {}/{}",
                    s.loose_ok, s.loose_compared
                );
                for e in &s.loose_examples {
                    println!("      {e}");
                }
            }
        }
        let missing: usize = offset_stats.values().map(|s| s.sub_missing).sum();
        println!("sub phases not computed (reference has some): {missing} logs");
        for (folder, s) in &offset_stats {
            if s.sub_missing > 0 {
                println!("  {folder}: {} logs without sub phases", s.sub_missing);
            }
        }
        for (folder, s) in &offset_stats {
            if s.sub_ok != s.sub_compared {
                println!("  {folder}: sub phases {}/{}", s.sub_ok, s.sub_compared);
                for e in &s.sub_examples {
                    println!("      {e}");
                }
            }
        }
        if offsets != logs || durations != logs {
            all_match = false;
        }
    }
    if opts.damage {
        println!("damage: {damage_failed} logs failed");
        for (field, s) in &damage_stats {
            println!(
                "  {field:<10} {:>5} compared, {:>5} mismatches",
                s.compared, s.mismatches
            );
            for e in s.examples.iter().take(if opts.verbose { 5000 } else { 3 }) {
                println!("      {e}");
            }
            if s.mismatches > 0 {
                all_match = false;
            }
        }
    }
    if opts.buffs {
        let compared: usize = buff_stats.values().map(|s| s.compared).sum();
        let bad: usize = buff_stats.values().map(|s| s.mismatches).sum();
        println!("buff graphs: {compared} compared, {bad} mismatches, {buff_failed} logs failed");
        let mut worst: Vec<_> = buff_stats
            .iter()
            .filter(|(_, s)| s.mismatches > 0)
            .collect();
        worst.sort_by_key(|(_, s)| std::cmp::Reverse(s.mismatches));
        for (id, s) in worst.iter().take(if opts.verbose { 40 } else { 12 }) {
            println!("  buff {id}: {}/{} differ", s.mismatches, s.compared);
            for e in s.examples.iter().take(1) {
                println!("      {e}");
            }
        }
        let extra: usize = buff_extra.values().map(|s| s.mismatches).sum();
        println!("buffs only in the Rust simulation: {extra}");
        for (id, s) in buff_extra.iter().take(if opts.verbose { 40 } else { 8 }) {
            println!("  buff {id}: {} players", s.mismatches);
            for e in s.examples.iter().take(1) {
                println!("      {e}");
            }
        }
        if bad > 0 || buff_failed > 0 || extra > 0 {
            all_match = false;
        }
    }
    Ok(all_match)
}

/// The fields of a player the core computes, as a comparable key.
fn player_key(player: &Value) -> String {
    let text = |key: &str| player.get(key).map_or(String::new(), ToString::to_string);
    format!(
        "{}|{}|{}|{}",
        text("name"),
        text("account"),
        text("group"),
        text("profession")
    )
}

/// Compares the player lists as sets of (name, account, group, profession): the C# list is sorted
/// with a culture sensitive comparison that is not reproduced here.
fn compare_players(
    stats: &mut BTreeMap<String, FieldStats>,
    label: &str,
    ours: &Value,
    reference: &Value,
) {
    let keys = |v: &Value| {
        let mut keys: Vec<String> = v
            .get("players")
            .and_then(Value::as_array)
            .map(|players| {
                players
                    .iter()
                    // friendly NPCs are added by the encounter logic, which is not ported
                    .filter(|p| p.get("friendlyNPC").and_then(Value::as_bool) != Some(true))
                    .map(player_key)
                    .collect()
            })
            .unwrap_or_default();
        keys.sort();
        keys
    };
    let (a, b) = (keys(ours), keys(reference));
    let s = stats.entry("players".to_string()).or_default();
    s.compared += 1;
    if a != b {
        s.mismatches += 1;
        let missing = b.iter().filter(|k| !a.contains(k)).count();
        let extra = a.iter().filter(|k| !b.contains(k)).count();
        s.examples.push(format!(
            "{label}: rust has {} players, reference {}; {missing} reference players missing, {extra} extra",
            a.len(),
            b.len()
        ));
    }
}

fn record(
    stats: &mut BTreeMap<String, FieldStats>,
    field: &str,
    label: &str,
    ours: Option<&Value>,
    reference: Option<&Value>,
) {
    let s = stats.entry(field.to_string()).or_default();
    s.compared += 1;
    // an absent value and `null` mean the same thing in the C# JSON
    let norm = |v: Option<&Value>| v.filter(|v| !v.is_null()).cloned();
    let (a, b) = (norm(ours), norm(reference));
    if a != b {
        s.mismatches += 1;
        s.examples.push(format!(
            "{label}: rust={} reference={}",
            a.map_or("<absent>".into(), |v| v.to_string()),
            b.map_or("<absent>".into(), |v| v.to_string())
        ));
    }
}

/// Parses `yyyy-MM-dd HH:mm:ss +HH:MM` (the `Std` time format of the C# JSON) to unix seconds.
/// `MISSING` and anything else that does not parse gives `None`.
fn unix_from_std_time(text: &str) -> Option<i64> {
    let (date, rest) = text.split_once(' ')?;
    let (time, zone) = rest.split_once(' ')?;
    let mut d = date.split('-').map(str::parse::<i64>);
    let (year, month, day) = (d.next()?.ok()?, d.next()?.ok()?, d.next()?.ok()?);
    let mut t = time.split(':').map(str::parse::<i64>);
    let (hour, minute, second) = (t.next()?.ok()?, t.next()?.ok()?, t.next()?.ok()?);
    let sign = match zone.as_bytes().first()? {
        b'+' => 1,
        b'-' => -1,
        _ => return None,
    };
    let (zh, zm) = zone[1..].split_once(':')?;
    let offset = sign * (zh.parse::<i64>().ok()? * 3600 + zm.parse::<i64>().ok()? * 60);
    Some(days_from_civil(year, month, day) * 86_400 + hour * 3600 + minute * 60 + second - offset)
}

/// Days since 1970-01-01 of a proleptic Gregorian date (Howard Hinnant's algorithm).
fn days_from_civil(year: i64, month: i64, day: i64) -> i64 {
    let y = if month <= 2 { year - 1 } else { year };
    let era = y.div_euclid(400);
    let yoe = y - era * 400;
    let mp = (month + 9) % 12;
    let doy = (153 * mp + 2) / 5 + day - 1;
    let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    era * 146_097 + doe - 719_468
}

struct Entry {
    folder: String,
    target: String,
    file: String,
}

fn read_manifest(path: &Path) -> Result<Vec<Entry>, Box<dyn Error>> {
    let text = std::fs::read_to_string(path)?;
    let text = text.strip_prefix('\u{FEFF}').unwrap_or(&text);
    let mut lines = text.lines().filter(|l| !l.is_empty());
    let header: Vec<&str> = lines.next().ok_or("empty manifest")?.split('\t').collect();
    let col = |name: &str| {
        header
            .iter()
            .position(|h| *h == name)
            .ok_or(format!("column {name} missing"))
    };
    let (folder, target, file) = (col("Folder")?, col("TargetId")?, col("File")?);
    Ok(lines
        .map(|line| {
            let c: Vec<&str> = line.split('\t').collect();
            Entry {
                folder: c[folder].to_string(),
                target: c[target].to_string(),
                file: c[file].to_string(),
            }
        })
        .collect())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_the_std_time_format() {
        assert_eq!(unix_from_std_time("1970-01-01 00:00:00 +00:00"), Some(0));
        assert_eq!(
            unix_from_std_time("2026-09-28 20:23:46 +02:00"),
            Some(1_790_619_826)
        );
        assert_eq!(
            unix_from_std_time("2026-09-28 18:23:46 +00:00"),
            Some(1_790_619_826)
        );
        assert_eq!(
            unix_from_std_time("2026-09-28 13:23:46 -05:00"),
            Some(1_790_619_826)
        );
        assert_eq!(unix_from_std_time("MISSING"), None);
    }

    #[test]
    fn absent_and_null_are_equal() {
        let mut stats = BTreeMap::new();
        record(&mut stats, "region", "x", None, Some(&Value::Null));
        record(&mut stats, "region", "x", Some(&Value::from("EU")), None);
        assert_eq!(stats["region"].compared, 2);
        assert_eq!(stats["region"].mismatches, 1);
    }
}
