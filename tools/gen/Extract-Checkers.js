// Reads the mechanic declarations of the C# encounter logics and writes
// docs/phase7/mechanic-filters.tsv: for each mechanic whose only addition is one checker lambda of
// a known shape, the filter that lambda stands for. Lambdas are code, so the reflection dump
// (`GW2EIParserReference --dump-mechanics`) cannot list them; Gen-Mechanics.ps1 joins both by
// logic class, mechanic type and short name.
// Usage: node tools/gen/Extract-Checkers.js
'use strict';
const fs = require('fs');
const path = require('path');
const repo = path.resolve(__dirname, '..', '..');
const root = path.join(repo, 'GW2EI.Library/GW2EI.Services/GW2EIEvtcParser/LogLogic');
const out = path.join(repo, 'docs/phase7/mechanic-filters.tsv');

function walk(d, o = []) {
  for (const f of fs.readdirSync(d)) {
    const p = path.join(d, f);
    if (fs.statSync(p).isDirectory()) walk(p, o);
    else if (p.endsWith('.cs')) o.push(p);
  }
  return o;
}

// index after the parenthesis that closes the one at s[i], skipping string and char literals
function balanced(s, i) {
  let depth = 0, inStr = false, quote = '';
  for (let j = i; j < s.length; j++) {
    const c = s[j];
    if (inStr) {
      if (c === String.fromCharCode(92) && quote === '"') { j++; continue; }
      if (c === quote) inStr = false;
      continue;
    }
    if (c === '"' || c === "'") { inStr = true; quote = c; continue; }
    if (c === '(') depth++;
    else if (c === ')' && --depth === 0) return j + 1;
  }
  return -1;
}

// numeric values of the TargetID enum; names defined by other constants are left out
const targetIds = new Map();
{
  const src = fs.readFileSync(path.join(root, '..', 'ParserHelpers/IDs/SpeciesIDs.cs'), 'utf8').replace(/\r/g, '');
  const start = src.indexOf('enum TargetID');
  const end = src.indexOf('\n    }', start);
  const consts = new Map();
  for (const m of src.matchAll(/const int ([A-Za-z0-9_]+) *= *(-?[0-9]+);/g)) consts.set(m[1], m[2]);
  for (const m of src.slice(start, end).matchAll(/^ *([A-Za-z0-9_]+) *= *(-?[0-9]+|SpeciesIDs[.][A-Za-z0-9_]+) *,/gm)) {
    const v = m[2].startsWith('SpeciesIDs.') ? consts.get(m[2].slice(11)) : m[2];
    if (v !== undefined) targetIds.set(m[1], v);
  }
}

// numeric values of the skill and buff constants
const skillIds = new Map();
{
  const src = fs.readFileSync(path.join(root, '..', 'ParserHelpers/IDs/SkillIDs.cs'), 'utf8').replace(/\r/g, '');
  for (const m of src.matchAll(/const long (\w+)\s*=\s*(\d+);/g)) skillIds.set(m[1], m[2]);
}

// ids of the species a checker lists, or null if one is not a plain number
function speciesIds(list) {
  const ids = [];
  for (const m of list.matchAll(/TargetID\.(\w+)/g)) {
    if (!targetIds.has(m[1])) return null;
    ids.push(targetIds.get(m[1]));
  }
  const rest = list.replace(/TargetID\.\w+/g, '').replace(/new List<TargetID>|\(int\)|[\[\]{}(),\s]/g, '');
  return ids.length && !rest ? ids : null;
}

function classify(chain) {
  // no stability plus a second checker
  if (chain.length === 2 && chain[0][0] === 'UsingBuffChecker' && chain[0][1] === 'Stability, false' && chain[1][0] === 'UsingChecker') {
    const inner = classify([chain[1]]);
    if (inner && /^applied=/.test(inner)) return 'nostab&' + inner;
    if (/^[(]\w+, *log[)] *=> *\w+[.]RemovedDuration > 0$/.test(chain[1][1])) return 'nostab&removed';
    return null;
  }
  // missile mechanics: the flags of the helper methods stand for a checker
  if (chain.length === 1 && chain[0][0] === 'WithMinions') return 'minions';
  if (chain.length === 1 && chain[0][0] === 'UsingReflected') return 'reflected';
  if (chain.length === 1 && chain[0][0] === 'UsingNotReflected') return 'notreflected';
  const checkers = chain.filter(x => x[0] === 'UsingChecker' || x[0] === 'UsingBuffChecker');
  if (checkers.length !== 1) return null;
  const [name, a] = checkers[0];
  let m;
  // the remover is a player (or a minion of one), or the removed from agent is one
  if ((m = /^[(][A-Za-z0-9_]+, *log[)] *=> *[A-Za-z0-9_]+[.](CreditedBy|By|To)[.]IsPlayer$/.exec(a))) return m[1] === 'To' ? 'toplayer' : 'byplayer';
  // a direct hit on an agent of one or two species
  if ((m = /^[(][A-Za-z0-9_]+, *log[)] *=> *[(]?[A-Za-z0-9_]+[.]To[.]IsSpecies[(]TargetID[.]([A-Za-z0-9_]+)[)](?: *[|][|] *[A-Za-z0-9_]+[.]To[.]IsSpecies[(]TargetID[.]([A-Za-z0-9_]+)[)])?[)]? *&& *[A-Za-z0-9_]+ is DirectHealthDamageEvent$/.exec(a))) {
    const ids = [m[1], m[2]].filter(Boolean).map(n => targetIds.get(n));
    if (ids.every(Boolean)) return 'species:to=' + ids.join(',') + '&direct';
  }
  // the target has (or has not) a buff when the event happens, possibly within a window
  if ((m = /^[(][A-Za-z0-9_]+, *log[)] *=> *(!?) *[A-Za-z0-9_]+[.]To[.]HasBuff[(]log, *([A-Za-z0-9_]+), *[A-Za-z0-9_]+[.]Time( *- *(?:ParserHelper[.])?ServerDelayConstant)?(, *(?:ParserHelper[.])?ServerDelayConstant)?[)]$/.exec(a))) {
    if (skillIds.has(m[2])) return 'buff:' + skillIds.get(m[2]) + ',' + (m[1] ? 'no' : 'has') + ',' + (m[3] ? 10 : 0) + ',' + (m[4] ? 10 : 0);
  }
  // the holder is not dead around the event: !X.To.IsDead(log, t - ServerDelayConstant, t + ServerDelayConstant)
  if (/^[(][A-Za-z0-9_]+, *log[)] *=> *![A-Za-z0-9_]+[.]To[.]IsDead[(]log, *([A-Za-z0-9_]+)[.]Time *- *(?:ParserHelper[.])?ServerDelayConstant, *\1[.]Time *[+] *(?:ParserHelper[.])?ServerDelayConstant[)]$/.test(a)) return "alive";
  // Dhuum: the target is of the species while a player is picked up by an echo; the player was not dead around the event
  if ((m = /^[(]\w+, *log[)] *=> *\w+[.]To[.]IsSpecies[(]TargetID[.](\w+)[)] *&& *EchoBreakbarMechanicChecker[(]log, *\w+[.]Time[)]$/.exec(a)) && targetIds.has(m[1]) && skillIds.has("EchosPickup")) return "pickedecho:" + targetIds.get(m[1]) + "," + skillIds.get("EchosPickup") + ",10";
  if ((m = /^[(](\w+), *log[)] *=> *![A-Za-z.]*log[.]CombatData[.]GetDeadEvents[(]\1[.]To[)][.]Any[(]x => Math[.]Abs[(]x[.]Time - \1[.]Time[)] <= ([0-9]+)[)]$/.exec(a))) return "nodead:" + m[2];
  // the application is skipped when it is an initial one after the first event of the buff on the target
  if ((m = /GetBuffDataByIDByDst[(](\w+), *\w+[.]To[)][.]FirstOrDefault[(][)]/.exec(a)) && /[.]Time [+] ServerDelayConstant && \w+[.]Initial/.test(a) && skillIds.has(m[1])) return "firstonly:" + skillIds.get(m[1]) + ":10";
  // Matthias: the sacrifice ended (long enough, the player alive) or failed
  if ((m = /^[(](\w+), *log[)] *=> *\1[.]RemovedDuration > ([0-9]+) && ![A-Za-z.]*log[.]CombatData[.]GetDeadEvents[(]\1[.]To[)][.]Any[(]x => \1[.]IsAtTime[(]x[)][)]$/.exec(a))) return "sacrificed:ended:" + m[2];
  if ((m = /^[(](\w+), *log[)] *=> *\1[.]RemovedDuration <= ([0-9]+) [|][|] [A-Za-z.]*log[.]CombatData[.]GetDeadEvents[(]\1[.]To[)][.]Any[(]x => \1[.]IsAtTime[(]x[)][)]$/.exec(a))) return "sacrificed:failed:" + m[2];
  // a hit (or not a damage event) is a hit for the hit mechanics
  if (/^\(\w+,\s*log\)\s*=>\s*(\w+)\.HasHit \|\| \1\.IsNotADamageEvent$/.test(a)) return 'anyhit';
  // the skill, or the encounter is in the mode
  if ((m = /^\(\w+,\s*log\)\s*=>\s*\w+\.SkillID == (\w+) \|\| log\.LogData\.EncounterIs(CM|NM)\(log, LogID, \w+\.Time\)$/.exec(a)) && skillIds.has(m[1])) return 'modeskill:' + skillIds.get(m[1]) + ':' + m[2].toLowerCase();
  // the removed duration of the buff
  if ((m = /^\((\w+),\s*log\)\s*=>\s*\1\.RemovedDuration (>|<=) (\d+|ServerDelayConstant)$/.exec(a))) return 'removed:' + (m[2] === '>' ? 'gt' : 'le') + ':' + (m[3] === 'ServerDelayConstant' ? 10 : m[3]);
  // the target is downed when the event happens
  if (/^\((\w+),\s*log\)\s*=>\s*\1\.To\.IsDowned\(log, \1\.Time\)$/.test(a)) return 'todowned';
  // a cast that was not interrupted and has a known end
  if (/^\((\w+),\s*log\)\s*=>\s*!\1\.IsInterrupted && !\1\.IsUnknown$/.test(a)) return 'knowncast';
  // no application of the buff on the target within a window of the event
  if ((m = /^\((\w+),\s*log\)\s*=>\s*!log\.CombatData\.GetBuffDataByIDByDst\((\w+), \1\.To\)\.Any\(x => x is BuffApplyEvent (\w+) && Math\.Abs\(\3\.Time - \1\.Time\) < (\d+)\)$/.exec(a)) && skillIds.has(m[2])) return 'noapply:' + skillIds.get(m[2]) + ':' + m[4];
  // Deimos: the first hit of the oil on a player that is not downed
  if (/FindActor\(\w+\.To\)/.test(a) && /downs\.Any\(x => x\.ContainsPoint\(\w+\.Time\)\)/.test(a) && /return !hitInDown/.test(a)) return 'notdowned';
  // Dhuum: the bomb was triggered by hand (not by death, the death mark or the spirit form)
  if (/GreaterDeathMark/.test(a) && /MortalCoilDhuum/.test(a) && /RemovedDuration < 50/.test(a)) return 'dhuumbomb';
  // the target is of the species and is (not) in an animated cast of the skill when the event happens
  if ((m = /^\((\w+),\s*log\)\s*=>\s*\1\.To\.IsSpecies\(TargetID\.(\w+)\) && (!?)log\.CombatData\.GetAnimatedCastData\((\w+)\)\.Any\(x => \1\.To\.Is\(x\.Caster\) && x\.Time < \1\.Time && \1\.Time < x\.ExpectedEndTime \+ ServerDelayConstant\)$/.exec(a)) && targetIds.has(m[2]) && skillIds.has(m[4])) return 'incast:' + targetIds.get(m[2]) + ':' + skillIds.get(m[4]) + ':' + (m[3] ? 'out' : 'in');
  // the health percent of the target when the event happens lies within a range (no health update counts as -1)
  {
    const get = "[A-Za-z0-9_]+[.]To[.]GetCurrentHealthPercent[(]log, *[A-Za-z0-9_]+[.]Time[)]";
    const bounds = (text, v) => {
      let lo = -1, hi = 100, ok = true, n = 0;
      for (const c of text.split('&&')) {
        const r = new RegExp("^ *" + v + " *(<=|>=) *([0-9]+) *$").exec(c);
        if (!r) { ok = false; break; }
        if (r[1] === '<=') hi = Number(r[2]); else lo = Number(r[2]);
        n++;
      }
      return ok && n ? lo + ":" + hi : null;
    };
    let r;
    if ((r = new RegExp("^[(][A-Za-z0-9_]+, *log[)] *=> *" + get + " *(<=|>=) *([0-9]+)$").exec(a))) return r[1] === "<=" ? "hp:-1:" + r[2] : "hp:" + r[2] + ":100";
    if ((r = new RegExp("^[(][A-Za-z0-9_]+, *log[)] *=> *[{] *var ([A-Za-z0-9_]+) *= *" + get + "; *return ([^;]*); *[}]$").exec(a))) {
      const b = bounds(r[2], r[1]);
      if (b) return "hp:" + b;
    }
  }
  // the target has none of several buffs when the event happens: !To.HasBuff(log, A, t - d) && !To.HasBuff(log, B, t - d)
  {
    const lead = /^[(][A-Za-z0-9_]+, *log[)] *=> */;
    const one = "![A-Za-z0-9_]+[.]To[.]HasBuff[(]log, *([A-Za-z0-9_]+), *[A-Za-z0-9_]+[.]Time(?: *- *([A-Za-z0-9_.]+))?[)]";
    if (lead.test(a)) {
      const body = a.replace(lead, '');
      const items = [...body.matchAll(new RegExp(one, 'g'))];
      const rest = body.replace(new RegExp(one, 'g'), '').split('&&').join('').trim();
      if (items.length >= 2 && rest === '') {
        const ids = items.map(x => skillIds.get(x[1]));
        const delays = items.map(x => (x[2] === undefined ? '0' : /^[0-9]+$/.test(x[2]) ? x[2] : /ServerDelayConstant$/.test(x[2]) ? '10' : ''));
        if (ids.every(Boolean) && delays.every(d => d !== '' && d === delays[0])) return 'nobuffs:' + ids.join(',') + ':' + delays[0];
      }
    }
  }
  // the target is of the species and has (or has not) a buff when the event happens
  if ((m = /^\(\w+,\s*log\)\s*=>\s*\w+\.To\.IsSpecies\(TargetID\.(\w+)\)\s*(?:&&|&)\s*(!?)\s*\w+\.To\.HasBuff\(log,\s*(\w+),\s*\w+\.Time(?:\s*-\s*(?:ParserHelper\.)?ServerDelayConstant)?\)$/.exec(a))) {
    if (targetIds.has(m[1]) && skillIds.has(m[3])) {
      const delay = /ServerDelayConstant/.test(a) ? 10 : 0;
      return 'speciesbuff:' + targetIds.get(m[1]) + ',' + skillIds.get(m[3]) + ',' + (m[2] ? 'no' : 'has') + ',' + delay;
    }
  }
  // the species of an agent of the event: the target ('to') or the source ('by')
  if ((m = /^\(\w+,\s*log\)\s*=>\s*\w+\.(To|By|From|CreditedBy|CreditedFrom|Src)\.Is(?:Any)?Species\((.*)\)$/.exec(a))) {
    const ids = speciesIds(m[2]);
    if (ids) return 'species:' + (m[1] === 'To' ? 'to' : 'by') + '=' + ids.join(',');
  }
  if (name === 'UsingBuffChecker' && a === 'Stability, false') return 'nostab';
  if ((m = /^\(\w+,\s*log\)\s*=>\s*\w+\.ActualDuration\s*(>=|<=|>|<)\s*(\d+)$/.exec(a))) {
    return { '>=': 'dur>=', '<=': 'dur<=', '>': 'dur>', '<': 'dur<' }[m[1]] + m[2];
  }
  if ((m = /^\(\w+,\s*log\)\s*=>\s*(!?)\w+\.IsInterrupted$/.exec(a))) return m[1] ? 'notinterrupted' : 'interrupted';
  if (/^\(\w+,\s*log\)\s*=>\s*\w+ is AnimatedCastEvent (\w+) && \1\.IsInterrupted$/.test(a)) return 'interrupted';
  if ((m = /^\(\w+,\s*log\)\s*=>\s*\w+\.AppliedDuration == (\d+)$/.exec(a))) return 'applied=' + m[1];
  if (/^\(\w+,\s*log\)\s*=>\s*\w+\.HealthDamage > 0$/.test(a)) return 'damage';
  if ((m = /^\(\w+,\s*log\)\s*=>\s*(!?)\w+\.Lost$/.exec(a))) return m[1] ? 'kept' : 'lost';
  if (/^\(\w+,\s*log\)\s*=>\s*\w+\.HasKilled$/.test(a)) return 'killed';
  if (/^\(\w+,\s*log\)\s*=>\s*\w+\.HasDowned$/.test(a)) return 'downed';
  if (/^\(\w+,\s*log\)\s*=>\s*\w+\.HasDowned \|\| \w+\.HasKilled$/.test(a)) return 'downedorkilled';
  return null;
}

const seen = new Map();
for (const file of walk(root)) {
  const s = fs.readFileSync(file, 'utf8').replace(/\r/g, '');
  const re = /new ([A-Za-z]+Mechanic)(?:<[^>]*>)?\(/g;
  let m;
  while ((m = re.exec(s))) {
    const open = m.index + m[0].length - 1;
    const end = balanced(s, open);
    if (end < 0) continue;
    const args = s.slice(open + 1, end - 1);
    const short = /\bnew\s*\(\s*"([^"]*)"/.exec(args);
    if (!short) continue;
    const chain = [];
    for (let k = end; ;) {
      const mm = /^\s*\.(\w+)\(/.exec(s.slice(k, k + 80));
      if (!mm) break;
      const o2 = k + mm[0].length - 1;
      const e2 = balanced(s, o2);
      if (e2 < 0) break;
      chain.push([mm[1], s.slice(o2 + 1, e2 - 1).replace(/\s+/g, ' ').trim()]);
      k = e2;
    }
    // only a checker, build ranges, the ignoring of the mechanic itself and sub mechanics that
    // split the events by stability may be added
    if (chain.some(x => !/^Using(Checker|BuffChecker|Ignored|Reflected|NotReflected|Weight)$/.test(x[0]) && !['WithBuilds', 'WithStabilitySubMechanic', 'WithSubMechanic', 'WithMinions'].includes(x[0]))) continue;
    for (const [name, a] of chain) {
      if (name === 'WithSubMechanic') {
        const bee = /new *[(] *"([^"]*)".*[)], *[(]time, actor, log[)] => (!?)IsFirstBee[(]time, actor[.]AgentItem, log[)]$/.exec(a);
        const subName = bee && /new SubMechanic[(].*? new *[(] *"([^"]*)"/.exec(a);
        if (bee && subName) {
          const subKey = [path.basename(file, '.cs'), 'SubMechanic', subName[1]].join('\t');
          if (!seen.has(subKey)) seen.set(subKey, new Set());
          seen.get(subKey).add('sub:' + short[1] + ':' + (bee[2] ? 'notfirstbee' : 'firstbee'));
        }
        continue;
      }
      if (name !== 'WithStabilitySubMechanic') continue;
      const sub = /^new SubMechanic[(].*? new *[(] *"([^"]*)".*, *(true|false)$/.exec(a);
      if (!sub) continue;
      const subKey = [path.basename(file, '.cs'), 'SubMechanic', sub[1]].join('	');
      if (!seen.has(subKey)) seen.set(subKey, new Set());
      seen.get(subKey).add('sub:' + short[1] + ':' + (sub[2] === 'true' ? 'stab' : 'nostab'));
    }
    const filter = classify(chain);
    const key = [path.basename(file, '.cs'), m[1], short[1]].join('\t');
    if (!seen.has(key)) seen.set(key, new Set());
    if (m[1] !== 'SubMechanic') seen.get(key).add(filter || '');
  }
}
const lines = ['Logic\tType\tShort\tFilter'];
for (const [key, filters] of [...seen].sort((a, b) => (a[0] < b[0] ? -1 : 1))) {
  // the same name declared twice with different shapes cannot be told apart
  if (filters.size === 1 && [...filters][0]) lines.push(key + '\t' + [...filters][0]);
}
fs.writeFileSync(out, lines.join('\n') + '\n');
console.log(lines.length - 1 + ' filters');
