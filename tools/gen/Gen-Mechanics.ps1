<#
 Generates rust/ei-data/src/generated/mechanics.rs from docs/phase7/mechanics.tsv (written by
 `GW2EIParserReference --dump-mechanics`) and docs/phase7/mechanic-filters.tsv (written by
 `node tools/gen/Extract-Checkers.js`): the encounter mechanics of the C# logics that need no
 sub mechanic, time clamper or enable condition and whose lambda, if any, is a known filter, so
 that data alone describes them.
 Usage: Gen-Mechanics.ps1 [-Tsv <mechanics.tsv>] [-Filters <mechanic-filters.tsv>] [-Out <mechanics.rs>]
#>
param([string]$Tsv = '', [string]$Filters = '', [string]$Out = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path))
if (-not $Tsv) { $Tsv = Join-Path $root 'docs\phase7\mechanics.tsv' }
if (-not $Filters) { $Filters = Join-Path $root 'docs\phase7\mechanic-filters.tsv' }
if (-not $Out) { $Out = Join-Path $root 'rust\ei-data\src\generated\mechanics.rs' }
$kinds = @{
    'PlayerDstHealthDamageHitMechanic' = 'PlayerDstHit'
    'PlayerDstBuffApplyMechanic' = 'PlayerDstBuffApply'
    'PlayerDstHealthDamageMechanic' = 'PlayerDstDamage'
    'EnemyCastStartMechanic' = 'EnemyCastStart'
    'EnemySrcMissileMechanic' = 'EnemySrcMissile'
    'EnemySrcHealthDamageMechanic' = 'EnemySrcDamage'
    'EnemySrcHealthDamageHitMechanic' = 'EnemySrcHit'
    'EnemyCastEndMechanic' = 'EnemyCastEnd'
    'EnemyDstBuffApplyMechanic' = 'EnemyDstBuffApply'
    'AchievementEligibilityMechanic' = 'Achievement'
    'SpawnMechanic' = 'Spawn'
    'EnemyDstBuffRemoveMechanic' = 'EnemyDstBuffRemove'
    'PlayerDstBuffRemoveMechanic' = 'PlayerDstBuffRemove'
    'PlayerDstFirstHealthDamageHitMechanic' = 'PlayerDstFirstHit'
    'EnemyStatusMechanic`1' = 'EnemyDead'
    'PlayerDstBuffRemoveSingleMechanic' = 'PlayerDstBuffRemoveSingle'
    'PlayerSrcHealthDamageHitMechanic' = 'PlayerSrcHit'
    'PlayerCastStartMechanic' = 'PlayerCastStart'
    'PlayerCastEndMechanic' = 'PlayerCastEnd'
    'PlayerSrcBuffApplyMechanic' = 'PlayerSrcBuffApply'
    'PlayerSrcBuffRemoveSingleFromMechanic' = 'PlayerSrcBuffRemoveSingleFrom'
    'PlayerSrcBuffRemoveFromMechanic' = 'PlayerSrcBuffRemoveFrom'
    'EnemyDstBuffRemoveSingleMechanic' = 'EnemyDstBuffRemoveSingle'
    'PlayerSrcAllHealthDamageHitsMechanic' = 'PlayerSrcAllHit'
    'PlayerDstEffectMechanic' = 'PlayerDstEffect'
    'PlayerSrcEffectMechanic' = 'PlayerSrcEffect'
    'EnemySrcEffectMechanic' = 'EnemySrcEffect'
    'EnemySrcEnemyDstBuffApplyMechanic' = 'EnemySrcEnemyDstBuffApply'
    'PlayerSrcHealthDamageMechanic' = 'PlayerSrcDamage'
    'PlayerBreakbarDamageMechanic' = 'PlayerBreakbarDamage'
    'PlayerSrcPlayerDstBuffApplyMechanic' = 'PlayerSrcPlayerDstBuffApply'
}
# the effect mechanics list GUIDs instead of ids and are only enabled by effect data
$effectKinds = @('PlayerDstEffect', 'PlayerSrcEffect', 'EnemySrcEffect')
# the filters each kind can evaluate ('dur' stands for the duration comparisons)
$allowed = @{
    'PlayerDstHit' = @('', 'nostab', 'damage', 'species', 'buff', 'anyhit', 'modeskill')
    'PlayerDstBuffApply' = @('', 'noapply', 'applied', 'species', 'clamp', 'nostab&applied', 'firstbee', 'notfirstbee')
    'PlayerSrcBuffApply' = @('', 'species', 'pickedecho', 'firstonly')
    'PlayerSrcBuffRemoveSingleFrom' = @('', 'alive')
    'PlayerSrcBuffRemoveFrom' = @('', 'toplayer', 'species')
    'EnemyDstBuffRemoveSingle' = @('', 'byplayer', 'alive')
    'PlayerSrcAllHit' = @('species')
    'Spawn' = @('')
    'EnemySrcMissile' = @('', 'species', 'reflected', 'notreflected')
    'EnemySrcDamage' = @('species', 'toplayer')
    'EnemySrcHit' = @('species', 'toplayer')
    'EnemyDstBuffRemove' = @('', 'species', 'removed')
    'PlayerDstBuffRemoveSingle' = @('')
    'EnemyDead' = @('')
    'PlayerDstFirstHit' = @('notdowned')
    'PlayerDstBuffRemove' = @('', 'species', 'dhuumbomb', 'removed', 'nodead', 'nostab&removed', 'sacrificed')
    'PlayerSrcHit' = @('', 'species', 'minions')
    'PlayerCastStart' = @('', 'dur', 'interrupted', 'notinterrupted', 'knowncast')
    'PlayerCastEnd' = @('', 'dur', 'interrupted', 'notinterrupted')
    'PlayerDstDamage' = @('', 'todowned', 'killed', 'downed', 'downedorkilled', 'species')
    'EnemyCastStart' = @('', 'dur', 'interrupted', 'notinterrupted')
    'EnemyCastEnd' = @('', 'dur', 'interrupted', 'notinterrupted')
    'EnemyDstBuffApply' = @('', 'incast', 'species', 'speciesbuff', 'nobuffs', 'hp')
    'Achievement' = @('lost', 'kept')
    'PlayerDstEffect' = @('')
    'PlayerSrcEffect' = @('')
    'EnemySrcEffect' = @('')
    'EnemySrcEnemyDstBuffApply' = @('', 'species')
    'PlayerSrcDamage' = @('', 'species')
    'PlayerBreakbarDamage' = @('', 'species', 'pickedecho')
    'PlayerSrcPlayerDstBuffApply' = @('')
}
$filterOf = @{}
foreach ($f in (Import-Csv -Delimiter "`t" -LiteralPath $Filters -Encoding UTF8)) {
    $filterOf["$($f.Logic)|$($f.Type)|$($f.Short)"] = $f.Filter
}
function Get-FilterExpr([string]$code) {
    switch -Regex ($code) {
        '^$' { return 'Filter::None' }
        '^nostab$' { return 'Filter::NoStability' }
        '^damage$' { return 'Filter::Damage' }
        '^lost$' { return 'Filter::Lost' }
        '^kept$' { return 'Filter::Kept' }
        '^killed$' { return 'Filter::Killed' }
        '^downed$' { return 'Filter::Downed' }
        '^downedorkilled$' { return 'Filter::DownedOrKilled' }
        '^applied=(\d+)$' { return "Filter::AppliedDuration($($Matches[1]))" }
        '^species:(to|by)=([-0-9,]+)(&direct)?$' { return "Filter::Species(Side::$(if ($Matches[1] -eq 'to') { 'To' } else { 'By' }), &[$($Matches[2])])" }
        '^speciesbuff:(\d+),(\d+),(has|no),(\d+)$' { return "Filter::SpeciesBuff { species: $($Matches[1]), buff: $($Matches[2]), present: $(if ($Matches[3] -eq 'has') { 'true' } else { 'false' }), delay: $($Matches[4]) }" }
        '^buff:([0-9]+),(has|no),([0-9]+),([0-9]+)$' { return "Filter::TargetBuff { buff: $($Matches[1]), present: $(if ($Matches[2] -eq 'has') { 'true' } else { 'false' }), delay: $($Matches[3]), window: $($Matches[4]) }" }
        '^nobuffs:([0-9,]+):([0-9]+)$' { return "Filter::TargetNoBuffs { buffs: &[$($Matches[1])], delay: $($Matches[2]) }" }
        '^clamp$' { return 'Filter::Clamped' }
        '^hp:(-?[0-9]+):([0-9]+)$' { return "Filter::TargetHealth { min: $($Matches[1]), max: $($Matches[2]) }" }
        '^alive$' { return 'Filter::TargetAlive' }
        '^reflected$' { return 'Filter::Reflected' }
        '^notreflected$' { return 'Filter::NotReflected' }
        '^pickedecho:(\d+),(\d+),(\d+)$' { return "Filter::SpeciesPlayerBuff { species: $($Matches[1]), buff: $($Matches[2]), window: $($Matches[3]) }" }
        '^nodead:(\d+)$' { return "Filter::NoDeathNear { window: $($Matches[1]) }" }
        '^firstonly:(\d+):(\d+)$' { return "Filter::FirstApplication { buff: $($Matches[1]), delay: $($Matches[2]) }" }
        '^nostab&applied=(\d+)$' { return "Filter::NoStabilityApplied($($Matches[1]))" }
        '^nostab&removed$' { return 'Filter::NoStabilityRemoved' }
        '^sacrificed:ended:(\d+)$' { return "Filter::RemovedAlive { min: $($Matches[1]) }" }
        '^sacrificed:failed:(\d+)$' { return "Filter::RemovedShortOrDead { min: $($Matches[1]) }" }
        '^firstbee$' { return 'Filter::FirstBee(true)' }
        '^notfirstbee$' { return 'Filter::FirstBee(false)' }
        '^minions$' { return 'Filter::WithMinions' }
        '^anyhit$' { return 'Filter::None' }
        '^incast:(-?\d+):(\d+):(in|out)$' { return "Filter::SpeciesInCast { species: $($Matches[1]), skill: $($Matches[2]), inside: $(if ($Matches[3] -eq 'in') { 'true' } else { 'false' }) }" }
        '^todowned$' { return 'Filter::TargetDowned' }
        '^notdowned$' { return 'Filter::TargetNotDowned' }
        '^knowncast$' { return 'Filter::CastCompleted' }
        '^dhuumbomb$' { return 'Filter::DhuumBomb' }
        '^noapply:(\d+):(\d+)$' { return "Filter::NoNearApply { buff: $($Matches[1]), window: $($Matches[2]) }" }
        '^removed:(gt|le):(\d+)$' { return $(if ($Matches[1] -eq 'gt') { "Filter::RemovedAbove($($Matches[2]))" } else { "Filter::RemovedAtMost($($Matches[2]))" }) }
        '^modeskill:(\d+):(cm|nm)$' { return "Filter::SkillOrMode { skill: $($Matches[1]), challenge: $(if ($Matches[2] -eq 'cm') { 'true' } else { 'false' }) }" }
        '^byplayer$' { return 'Filter::ByPlayer' }
        '^toplayer$' { return 'Filter::ToPlayer' }
        '^interrupted$' { return 'Filter::Interrupted' }
        '^notinterrupted$' { return 'Filter::NotInterrupted' }
        '^dur>=(\d+)$' { return "Filter::DurationAtLeast($($Matches[1]))" }
        '^dur>(\d+)$' { return "Filter::DurationAbove($($Matches[1]))" }
        '^dur<=(\d+)$' { return "Filter::DurationAtMost($($Matches[1]))" }
        '^dur<(\d+)$' { return "Filter::DurationBelow($($Matches[1]))" }
    }
    throw "unknown filter $code"
}
$rows = Import-Csv -Delimiter "`t" -LiteralPath $Tsv -Encoding UTF8
$sb = New-Object System.Text.StringBuilder
function L([string]$s) { [void]$sb.Append($s).Append("`n") }
L '// @generated by tools/gen/Gen-Mechanics.ps1 from docs/phase7/mechanics.tsv. Do not edit.'
L '//! The encounter mechanics of the C# logics that are described by data alone.'
L ''
L '/// What a mechanic looks for.'
L '#[derive(Debug, Clone, Copy, PartialEq, Eq)]'
L 'pub enum Kind {'
L '    /// A hit (`HasHit`) of one of the skills on a player (`PlayerDstHealthDamageHitMechanic`).'
L '    PlayerDstHit,'
L '    /// One of the buffs applied to a player (`PlayerDstBuffApplyMechanic`).'
L '    PlayerDstBuffApply,'
L '    /// One stack of the buff removed from a player (`PlayerDstBuffRemoveSingleMechanic`).'
L '    PlayerDstBuffRemoveSingle,'
L '    /// The first hit of one of the skills by an agent on a player (`PlayerDstFirstHealthDamageHitMechanic`).'
L '    PlayerDstFirstHit,'
L '    /// A death record of an enemy of one of the species in `ids` (`EnemyStatusMechanic<DeadEvent>`, Qadim: pyres).'
L '    EnemyDead,'
L '    /// Any damage event with one of the skills on a player (`PlayerDstHealthDamageMechanic`).'
L '    PlayerDstDamage,'
L '    /// Damage of one of the skills by an enemy (`EnemySrcHealthDamageMechanic`).'
L '    EnemySrcDamage,'
L '    /// Hit of one of the skills by an enemy (`EnemySrcHealthDamageHitMechanic`).'
L '    EnemySrcHit,'
L '    /// A missile of one of the skills an enemy created (`EnemySrcMissileMechanic`).'
L '    EnemySrcMissile,'
L '    /// The start of an animated cast of one of the skills by an enemy (`EnemyCastStartMechanic`).'
L '    EnemyCastStart,'
L '    /// The end of an animated cast of one of the skills by an enemy (`EnemyCastEndMechanic`).'
L '    EnemyCastEnd,'
L '    /// One of the buffs applied to an enemy (`EnemyDstBuffApplyMechanic`).'
L '    EnemyDstBuffApply,'
L '    /// The loss or keeping of an achievement; the ids are achievement ids (`AchievementEligibilityMechanic`).'
L '    Achievement,'
L '    /// An agent of one of the species appears (`SpawnMechanic`); the ids are species ids.'
L '    Spawn,'
L '    /// All stacks of a buff are removed from an enemy (`EnemyDstBuffRemoveMechanic`).'
L '    EnemyDstBuffRemove,'
L '    /// All stacks of a buff are removed from a player (`PlayerDstBuffRemoveMechanic`).'
L '    PlayerDstBuffRemove,'
L '    /// One stack of a buff a player removed, counted per stack (`PlayerSrcBuffRemoveSingleFromMechanic`).'
L '    PlayerSrcBuffRemoveSingleFrom,'
L '    /// All stacks of a buff a player removed (`PlayerSrcBuffRemoveFromMechanic`).'
L '    PlayerSrcBuffRemoveFrom,'
L '    /// One stack of a buff removed from an enemy, counted per stack (`EnemyDstBuffRemoveSingleMechanic`).'
L '    EnemyDstBuffRemoveSingle,'
L '    /// A direct hit of a player with any skill (`PlayerSrcAllHealthDamageHitsMechanic`); the filter names the species hit.'
L '    PlayerSrcAllHit,'
L '    /// A hit of a player with one of the skills (`PlayerSrcHealthDamageHitMechanic`).'
L '    PlayerSrcHit,'
L '    /// The start of an animated cast of one of the skills by a player (`PlayerCastStartMechanic`).'
L '    PlayerCastStart,'
L '    /// The end of an animated cast of one of the skills by a player (`PlayerCastEndMechanic`).'
L '    PlayerCastEnd,'
L '    /// One of the buffs a player applied (`PlayerSrcBuffApplyMechanic`).'
L '    PlayerSrcBuffApply,'
L '    /// An effect located at a player (`PlayerDstEffectMechanic`).'
L '    PlayerDstEffect,'
L '    /// An effect a player created (`PlayerSrcEffectMechanic`).'
L '    PlayerSrcEffect,'
L '    /// An effect an enemy or the environment created (`EnemySrcEffectMechanic`).'
L '    EnemySrcEffect,'
L '    /// One of the buffs an enemy applied to an enemy (`EnemySrcEnemyDstBuffApplyMechanic`).'
L '    EnemySrcEnemyDstBuffApply,'
L '    /// Any damage event with one of the skills by a player (`PlayerSrcHealthDamageMechanic`).'
L '    PlayerSrcDamage,'
L '    /// Breakbar damage of a player (`PlayerBreakbarDamageMechanic`); no skill ids.'
L '    PlayerBreakbarDamage,'
L '    /// One of the buffs a player applied to a player (`PlayerSrcPlayerDstBuffApplyMechanic`).'
L '    PlayerSrcPlayerDstBuffApply,'
L '}'
L ''
L '/// The agent of the event whose species is checked.'
L '#[derive(Debug, Clone, Copy, PartialEq, Eq)]'
L 'pub enum Side {'
L '    /// The target (`To`).'
L '    To,'
L '    /// The source (`By`, `From`, `CreditedBy`).'
L '    By,'
L '}'
L ''
L '/// The check a mechanic adds to its kind (the lambda of `UsingChecker`).'
L '#[derive(Debug, Clone, Copy, PartialEq, Eq)]'
L 'pub enum Filter {'
L '    /// None.'
L '    None,'
L '    /// The player has no stability 10 ms before (`UsingBuffChecker(Stability, false)`).'
L '    NoStability,'
L '    /// The hit does damage (`HealthDamage > 0`).'
L '    Damage,'
L '    /// The event kills (`HasKilled`).'
L '    Killed,'
L '    /// The event downs (`HasDowned`).'
L '    Downed,'
L '    /// The event downs or kills.'
L '    DownedOrKilled,'
L '    /// The cast lasted at least so long (`ActualDuration >= n`).'
L '    DurationAtLeast(i64),'
L '    /// The cast lasted longer (`ActualDuration > n`).'
L '    DurationAbove(i64),'
L '    /// The cast lasted less (`ActualDuration < n`).'
L '    DurationBelow(i64),'
L '    /// The cast lasted at most so long (`ActualDuration <= n`).'
L '    DurationAtMost(i64),'
L '    /// The achievement was lost (`Lost`).'
L '    Lost,'
L '    /// The achievement was kept (`!Lost`).'
L '    Kept,'
L '    /// The buff was applied for exactly so long in ms (`AppliedDuration == n`).'
L '    AppliedDuration(i64),'
L '    /// The cast was interrupted.'
L '    Interrupted,'
L '    /// The agent that removed the buff is a player (`CreditedBy.IsPlayer`).'
L '    ByPlayer,'
L '    /// The agent the buff was removed from is a player (`To.IsPlayer`).'
L '    ToPlayer,'
L '    /// The cast was not interrupted.'
L '    NotInterrupted,'
L '    /// An agent of one of the species (the mechanic ids stay the skill or buff ids) is the target or the source.'
L '    Species(Side, &''static [i64]),'
L '    /// The target has (`present`) or has not a buff when the event happens, `delay` ms before it and within `window` ms around that time (`To.HasBuff`).'
L '    TargetBuff {'
L '        /// Buff id.'
L '        buff: i64,'
L '        /// Whether the buff has to be there.'
L '        present: bool,'
L '        /// How long before the event the buff is looked for, in ms.'
L '        delay: i64,'
L '        /// Window around that time, in ms (0 for the point in time).'
L '        window: i64,'
L '    },'
L '    /// The time of the event is not before the start of the fight (`UsingTimeClamper`).'
L '    Clamped,'
L '    /// The health percent of the target when the event happens is within `min..=max` (-1 without health updates).'
L '    TargetHealth {'
L '        /// Lowest percent.'
L '        min: i64,'
L '        /// Highest percent.'
L '        max: i64,'
L '    },'
L '    /// The agent the buff is removed from is not dead within 10 ms of the event (`!To.IsDead`).'
L '    TargetAlive,'
L '    /// The missile was launched back at its source (`UsingReflected`).'
L '    Reflected,'
L '    /// The missile was not launched back at its source (`UsingNotReflected`).'
L '    NotReflected,'
L '    /// The target is of the species and a player has the buff within `window` ms (Dhuum, picked up by an echo).'
L '    SpeciesPlayerBuff {'
L '        /// Species id.'
L '        species: i64,'
L '        /// Buff id.'
L '        buff: i64,'
L '        /// Window around the event, in ms.'
L '        window: i64,'
L '    },'
L '    /// The affected player has no death record within `window` ms of the event.'
L '    NoDeathNear {'
L '        /// Window around the event, in ms.'
L '        window: i64,'
L '    },'
L '    /// An initial application more than `delay` ms after the first event of the buff on the target does not count.'
L '    FirstApplication {'
L '        /// Buff id.'
L '        buff: i64,'
L '        /// Tolerance in ms.'
L '        delay: i64,'
L '    },'
L '    /// The player has no stability 10 ms before and the buff is applied for exactly this long.'
L '    NoStabilityApplied(i64),'
L '    /// The player has no stability 10 ms before and the removal took some duration.'
L '    NoStabilityRemoved,'
L '    /// The buff removal took more than `min` ms and the player did not die at the time (Matthias).'
L '    RemovedAlive {'
L '        /// Longest removed duration that still counts as failed, in ms.'
L '        min: i64,'
L '    },'
L '    /// The buff removal took up to `min` ms or the player died at the time (Matthias).'
L '    RemovedShortOrDead {'
L '        /// Longest removed duration that counts as failed, in ms.'
L '        min: i64,'
L '    },'
L '    /// Whether no other player had the biting swarm shortly before (`true`: the first application).'
L '    FirstBee(bool),'
L '    /// A hit by a minion of a player counts for the player.'
L '    WithMinions,'
L '    /// The buff was removed with a duration above the value in ms (`RemovedDuration >`).'
L '    RemovedAbove(i64),'
L '    /// The buff was removed with a duration of at most the value in ms (`RemovedDuration <=`).'
L '    RemovedAtMost(i64),'
L '    /// The affected player is downed when the event happens.'
L '    TargetDowned,'
L '    /// The affected player is not downed when the event happens.'
L '    TargetNotDowned,'
L '    /// The cast was not interrupted and has a known end.'
L '    CastCompleted,'
L '    /// Dhuum: the bomb was triggered by hand (`Dhuum` Bomb Trig).'
L '    DhuumBomb,'
L '    /// The player got no application of the buff within `window` ms of the event.'
L '    NoNearApply {'
L '        /// Buff id.'
L '        buff: i64,'
L '        /// Window around the event, in ms.'
L '        window: i64,'
L '    },'
L '    /// The target is of the species and is (`inside`) or is not in an animated cast of the skill.'
L '    SpeciesInCast {'
L '        /// Species id.'
L '        species: i64,'
L '        /// Skill id of the cast.'
L '        skill: i64,'
L '        /// Whether the target has to be in the cast.'
L '        inside: bool,'
L '    },'
L '    /// The skill is the one, or the encounter is (not) in challenge mode.'
L '    SkillOrMode {'
L '        /// Skill id.'
L '        skill: i64,'
L '        /// Whether the other records need challenge mode.'
L '        challenge: bool,'
L '    },'
L '    /// The target has none of the buffs `delay` ms before the event (`!To.HasBuff` for each).'
L '    TargetNoBuffs {'
L '        /// Buff ids.'
L '        buffs: &''static [i64],'
L '        /// How long before the event the buffs are looked for, in ms.'
L '        delay: i64,'
L '    },'
L '    /// The target is of the species and has (`present`) or has not a buff `delay` ms before the event (`HasBuff`).'
L '    SpeciesBuff {'
L '        /// Species id.'
L '        species: i64,'
L '        /// Buff id.'
L '        buff: i64,'
L '        /// Whether the buff has to be there.'
L '        present: bool,'
L '        /// How long before the event the buff is looked for, in ms.'
L '        delay: i64,'
L '    },'
L '}'
L ''
L '/// One mechanic of an encounter logic.'
L '#[derive(Debug, Clone, Copy)]'
L 'pub struct Mechanic {'
L '    /// Trigger id of the log the logic is chosen by.'
L '    pub trigger_id: i32,'
L '    /// What it looks for.'
L '    pub kind: Kind,'
L '    /// The check the mechanic adds.'
L '    pub filter: Filter,'
L '    /// Skill or buff ids.'
L '    pub ids: &''static [i64],'
L '    /// GUIDs of the effects (effect mechanics only), as in `effect_guids`.'
L '    pub guids: &''static [[u8; 16]],'
L '    /// Short name, as in the JSON.'
L '    pub name: &''static str,'
L '    /// First and last (exclusive) GW2 build the mechanic is available in.'
L '    pub builds: (u64, u64),'
L '    /// First and last (exclusive) arcdps build the mechanic is available in.'
L '    pub evtc_builds: (i32, i32),'
L '    /// For a sub mechanic: whether the affected player has (`Some(true)`) or has not stability 10 ms before.'
L '    pub stability: Option<bool>,'
L '}'
L ''
L '/// All mechanics, ordered by trigger id.'
L 'pub const MECHANICS: &[Mechanic] = &['
$n = 0
# the mechanics themselves and the sub mechanics that split their events by stability
$items = New-Object System.Collections.ArrayList
foreach ($r in $rows) {
    if ($kinds.ContainsKey($r.Type)) {
        [void]$items.Add([pscustomobject]@{ Row = $r; Name = $r.Short; Stab = 'none'; Trigger = [int]$r.Trigger })
    } elseif ($r.Type -eq 'SubMechanic') {
        $info = $filterOf["$($r.Logic)|SubMechanic|$($r.Short)"]
        if ($info -notmatch '^sub:(.*):(stab|nostab|firstbee|notfirstbee)$') { continue }
        $parent = $rows | Where-Object { $_.Trigger -eq $r.Trigger -and $_.Logic -eq $r.Logic -and $_.Short -eq $Matches[1] -and $kinds.ContainsKey($_.Type) } | Select-Object -First 1
        if ($parent) {
            [void]$items.Add([pscustomobject]@{ Row = $parent; Name = $r.Short; Stab = $Matches[2]; Trigger = [int]$r.Trigger })
        }
    }
}
foreach ($item in ($items | Sort-Object Trigger)) {
    $r = $item.Row
    $stab = $item.Stab
    $subCode = ''
    if ($stab -eq 'firstbee' -or $stab -eq 'notfirstbee') { $subCode = $stab; $stab = 'sub' }
    $kind = $kinds[$r.Type]
    $isEffect = $effectKinds -contains $kind
    # the pyres of Qadim by species: protect -4, stability -5, retaliation -6 (before the May 2021 balance), resolution -13
    $deadIds = ''
    if ($kind -eq 'EnemyDead') {
        $deadIds = switch ($r.Short) { 'Pyre.P.K' { '-4' } 'Pyre.S.K' { '-5' } 'Pyre.R.K' { if ($r.MaxBuild -eq '115190') { '-6' } else { '-13' } } default { '' } }
        if (-not $deadIds) { continue }
    }
    # an effect mechanic's only condition is that the log has effect data
    $enables = if ($isEffect -or $kind -eq 'EnemySrcMissile') { '1' } else { '0' }
    if ($r.Enables -ne $enables) { continue }
    # the minions of a player count for a hit by the player
    if ($r.Minions -ne '0' -and $kind -ne 'PlayerSrcHit') { continue }
    # a mechanic that is ignored only shows through its sub mechanics
    if ($stab -eq 'none' -and $r.Ignored -ne '0') { continue }
    $code = ''
    if ($r.Checkers -ne '0') {
        if ($r.Checkers -ne '1' -and $r.Checkers -ne '2') { continue }
        $code = $filterOf["$($r.Logic)|$($r.Type)|$($r.Short)"]
        # the mechanics of the shared base class of the Shattered Observatory encounters
        if (-not $code -and @('Skorvald', 'Arkk', 'Artsariiv') -contains $r.Logic) { $code = $filterOf["ShatteredObservatory|$($r.Type)|$($r.Short)"] }
        if (-not $code) { continue }
        if ($r.Checkers -eq '2' -and $code -notmatch '^nostab&') { continue }
    }
    if ($subCode) { if ($code) { continue } else { $code = $subCode } }
    if ($r.Minions -ne '0') { if ($code) { continue } else { $code = 'minions' } }
    # the time clamper `Math.Max(encounterPhase.Start, time)` of the buff applications to players
    if ($r.Clamper -ne '0') {
        if ($code -eq '' -and $kind -eq 'PlayerDstBuffApply') { $code = 'clamp' } else { continue }
    }
    $base = if ($code -match '^dur') { 'dur' } elseif ($code -match '^applied=') { 'applied' } elseif ($code -match '^species:') { 'species' } elseif ($code -match '^speciesbuff:') { 'speciesbuff' } elseif ($code -match '^buff:') { 'buff' } elseif ($code -match '^nobuffs:') { 'nobuffs' } elseif ($code -match '^hp:') { 'hp' } elseif ($code -match '^incast:') { 'incast' } elseif ($code -match '^noapply:') { 'noapply' } elseif ($code -match '^removed:') { 'removed' } elseif ($code -match '^modeskill:') { 'modeskill' } elseif ($code -match '^pickedecho:') { 'pickedecho' } elseif ($code -match '^nostab&applied=') { 'nostab&applied' } elseif ($code -match '^sacrificed:') { 'sacrificed' } elseif ($code -match '^nodead:') { 'nodead' } elseif ($code -match '^firstonly:') { 'firstonly' } else { $code }
    # the stable species with negative ids (gadgets) are not known here, only the permanent embodiments and the pushable void amalgamate (-23)
    if ($code -match '^species:' -and (((($code -split '=')[1] -replace '&direct', '') -split ',') | Where-Object { [int]$_ -lt 0 -and [int]$_ -ne -23 -and [int]$_ -ne -35 -and [int]$_ -ne -62 -and [int]$_ -ne -63 -and [int]$_ -ne -93 -and ([int]$_ -gt -53 -or [int]$_ -lt -58) })) { continue }
    if ($allowed[$kind] -notcontains $base) { continue }
    # the hits of all skills only count direct damage, which only that check says
    if (($kind -eq 'PlayerSrcAllHit') -ne ($code -match '&direct')) { continue }
    # negative ids are gadget interactions and emotes, no animated casts
    if ($kind -in @('PlayerCastStart', 'PlayerCastEnd') -and $r.Ids -match '-' -and $r.Ids -ne '-58') { continue }
    $name = $item.Name.Replace('\', '\\').Replace('"', '\"')
    $ids = if ($deadIds) { $deadIds } else { $r.Ids }
    $guids = ''
    if ($isEffect) {
        # the 16 bytes in reading order of the 32 hex digits, as in ei-data's effect_guids
        $guids = (($r.Ids -split ',') | ForEach-Object {
            $hex = $_.Replace('-', '')
            '[' + ((0..15 | ForEach-Object { '0x' + $hex.Substring(2 * $_, 2).ToUpper() }) -join ', ') + ']'
        }) -join ', '
        $ids = ''
    }
    L ("    Mechanic {{ trigger_id: {0}, kind: Kind::{1}, filter: {8}, ids: &[{2}], guids: &[{9}], name: ""{3}"", builds: ({4}, {5}), evtc_builds: ({6}, {7}), stability: {10} }}," -f $r.Trigger, $kind, $ids, $name, $r.MinBuild, $r.MaxBuild, $r.MinEvtc, $r.MaxEvtc, (Get-FilterExpr $code), $guids, $(if ($stab -eq 'stab') { 'Some(true)' } elseif ($stab -eq 'nostab') { 'Some(false)' } else { 'None' }))
    $n++
}
L '];'
[System.IO.File]::WriteAllText($Out, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))
Write-Host "$n mechanics"
