# Mechaniken, Stand

Stand 2026-11-25, Branch `phase1-ingest`. Code: `rust/ei-core/src/mechanics.rs`, Vergleich in `rust/ei-parity` (`--damage`, Zeile `mechanics (generic)`).

## Umfang in C#

Die Mechaniken stehen in `MechanicList` der Encounter-Logiken (`LogLogic`-Konstruktor für die allgemeinen, je Klasse für die encounterspezifischen). Sie bestehen aus einem Typ (Schaden, Cast, Buff, Status, Effekt, Missile, Spawn, Erfolgsbedingung), den Skill-IDs, Namen, Darstellung und häufig einem Lambda als Prüfung (`UsingChecker`, `UsingEnable`, Zeitbegrenzer, Untermechaniken). Die Referenz-JSONs enthalten 1.966 Mechanik-Einträge in 726 verschiedenen Namen; aufgeführt wird nur, was Ereignisse hat.

Lambdas lassen sich nicht wie die Buffs oder Ziele aus dem Quelltext oder per Reflexion als Daten ausgeben. Der Plan-Punkt 4.3 ("Mechaniken als generierte Daten") gilt deshalb nur für den Teil ohne Prüfung; der Rest muss je Mechanik als Code oder als eigener Auswertertyp portiert werden.

## Portiert

Die allgemeinen Mechaniken, die jedes Log hat (`LogLogic`-Konstruktor):

| Name | Quelle |
| --- | --- |
| `Dead`, `Downed`, `Got up` | Statuswechsel Tod, Niedergang, Aufstehen der Spieler |
| `DC`, `Resp` | Despawn und Spawn der Spieler; Datensätze ohne Adresse, aber mit Instanz-ID, gehören dem Spieler mit dieser ID, der um die Zeit bekannt ist (`orphanedSrcInstidCombatItems`) |
| `Res` | Beginn der Animation des Wiederbelebens (Skill 1066); eine Animation, die in derselben Millisekunde endet, zählt nicht |
| `Miss.Qck`, `Miss.Alac` | Buff-Anwendungen (Schnelligkeit, Tempo) der Gruppe: je Geber der Untergruppe die Folgen innerhalb von 15 ms; wer fehlt, obwohl er lebt und verbunden ist, bekommt den Eintrag. Quickness: Lively-Lute-Wellen innerhalb von 1.100 ms nach dem Zauberbeginn zählen als eine Folge (auch ein Zauber, der vor dem Log begann, nur mit Ende-Datensatz). Nur Spieler, die am Kampf teilnahmen (Schaden, Schaden erlitten oder Buff an andere); die anderen fehlen in der Spielerliste von C# |
| `Knck.Dwn`, `Knck.Pll`, `Flt`, `Lnch`, `Lckt`, `Wtr.Flt.Snk` | Crowd Control (Ergebnis 12) auf Spieler, nach dem generischen arcdps-Skill |

Zeiten sind relativ zum Kampfbeginn, nur Ereignisse im Kampf zählen.

## Encounter-Mechaniken aus Daten

`GW2EIParserReference --dump-mechanics docs/phase7/mechanics.tsv` liest per Reflexion die Mechanik-Listen aller Logiken (1.642 Einträge: Typ, Skill-IDs, Kurzname, Abklingzeit, Builds und die Merker, ob Lambda, Untermechanik, Zeitbegrenzer, Aktivierungsbedingung oder Minions daran hängen). `tools/gen/Gen-Mechanics.ps1` erzeugt daraus `ei-data/src/generated/mechanics.rs` mit den Einträgen **ohne** Zusatz, soweit der Typ portiert ist:

| Typ | Einträge (ohne Zusatz / alle) | Auswertung |
| --- | ---: | --- |
| `PlayerDstHealthDamageHitMechanic` | 592 / 669 | Treffer (direkt: normal, kritisch, Streifschuss; Buff-Schaden: Ergebnis 14 bis 18) mit der Skill-ID auf einen Spieler |
| `PlayerDstBuffApplyMechanic` | 327 / 386 | Buff-Anwendung (auch Anfangszustand) auf einen Spieler |
| `EnemyCastStartMechanic` | 91 | Beginn eines animierten Zaubers eines Gegners |
| `EnemyCastEndMechanic` | 5 | Ende (Beginn + tatsächliche Dauer) eines animierten Zaubers eines Gegners |
| `EnemyDstBuffApplyMechanic` | 84 | Buff-Anwendung (auch Anfangszustand) auf einen Gegner |
| `SpawnMechanic` | 18 | erstes Auftreten der Agenten der Spezies (Gegner) |
| `EnemyDstBuffRemoveMechanic`, `PlayerDstBuffRemoveMechanic` | 5, 4 | Entfernen aller Stapel (Datensatz "Entfernen alle"; betroffen ist die Quelle des Datensatzes, nicht das Ziel) von einem Gegner, von einem Spieler |
| `PlayerSrcHealthDamageHitMechanic` | 10 | Treffer eines Spielers mit der Fertigkeit |
| `PlayerSrcBuffApplyMechanic` | 4 | Buff-Anwendung eines Spielers (Quelle ist der Spieler, bei Dienern ihr Besitzer; nur Prüfung der Spezies des Ziels) |
| `PlayerDstEffectMechanic`, `PlayerSrcEffectMechanic` | 26, 14 | Effekt (GUID über die Zuordnung Effekt-ID zu GUID des Logs; Datensätze Effekt 45 und 51, Boden- und Agenten-Effekt), der an einem Spieler liegt oder von einem Spieler stammt. Effekte auf einer beweglichen Plattform (Flanking-Merker) fallen wie in C# weg; nur bei Logs mit Effektdaten |
| `EnemySrcEffectMechanic` | 13 | Effekt von einem Gegner oder, ohne Namen der Quelle, von der Umgebung ("Environment") |
| `PlayerSrcAllHealthDamageHitsMechanic` | 2 | Direkte Treffer eines Spielers mit beliebiger Fertigkeit; nur mit der Prüfung auf die Spezies des Ziels |
| `PlayerSrcBuffRemoveSingleFromMechanic`, `EnemyDstBuffRemoveSingleMechanic` | 2, 1 | Entfernen von Stapeln, je Stapel ein Ereignis: ein Datensatz "Entfernen alle" zählt so oft, wie er Stapel entfernt (`result`), ein Datensatz "Einzeln entfernen" (Merker 2) einmal. Quelle des Entfernens ist der Spieler (Ziel des Datensatzes); bei Gegnern ist das Ziel der Gegner und die Prüfung `byplayer` verlangt einen Spieler als Quelle. Diener sind nicht aufgelöst |
| `PlayerSrcBuffRemoveFromMechanic` | 1 | Entfernen aller Stapel durch einen Spieler, einmal je Datensatz; Prüfung `toplayer`: das Ziel ist ein Spieler |
| `skill:id,cm` / `skill:id,nm` (2) | Treffer auf Spieler | die Fertigkeit ist die genannte oder der Kampf ist im Challenge-Modus (bzw. nicht): Drachenleere, Explosion der Leere. Der Modus der Drachenleere (`GetLogMode`) ist ohne die Prüfung der Gesundheit der Leeren-Drachen portiert (sie werden aus einem Gadget erzeugt): mehr als 5 Leeren-Schmelzer gleichzeitig, sonst Rückfall über Erfolgs-Effekt, Leeren-Goliath oder Buff Leere-Ermächtigung |
| `HasHit || IsNotADamageEvent` | Treffer auf Spieler | bei Treffer-Mechaniken wirkungslos (Treffer ist schon Voraussetzung) |
| `PlayerDstBuffRemoveSingleMechanic` | 1 | Entfernen eines Stapels eines Buffs von einem Spieler (Vloxx: Aufstieg entfernt) |
| `removed:gt:N` / `removed:le:N` (2) | Buff-Entfernen von Spielern und Gegnern | `RemovedDuration > N` bzw. `<= N` (Vloxx Fixierung verloren, Faultierion Betäubung gebrochen) |
| Minen (`TargetID.Mine`, -35) | Spezies | McLeod: Agenten mit 1494 Leben und Hitbox 100 (`Escort.FindMines`) |
| `EnemyStatusMechanic<DeadEvent>` (`EnemyDead`) | 4 | Tod der Scheiterhaufen-Wächter bei Qadim nach Spezies (Schutz -4, Stabilität -5, Vergeltung -6, Entschlossenheit -13): die Spezies folgt aus der ersten Position (`Qadim.FindPyres`), der Name ist `Protect`/`Stab`/`Retal`/`Resolution` plus Name, bei mehreren mit Nummer. `Pyre.K` (unbekannte Position) bleibt ohne Auswertung |
| `PlayerDstFirstHealthDamageHitMechanic` | 1 | erster Treffer einer Quelle auf einen Spieler (Deimos, schwarzes Öl) mit der Prüfung, dass das Ziel nicht am Boden liegt |
| `todowned`, `notdowned` | Schaden/Treffer auf Spieler | das Ziel liegt (nicht) am Boden: Segment vom Boden-Datensatz bis zum nächsten Statuswechsel |
| `knowncast` | Zauber | nicht unterbrochen und mit bekanntem Ende (Sabetha, Schwere Bombe) |
| `noapply:buff:ms` | Buff-Anwendung auf Spieler | keine Anwendung des Buffs auf das Ziel im Fenster (Spukende Statue, Beruhigende Wasser) |
| `dhuumbomb` | Buff-Entfernen von Spielern | Dhuums Bombe von Hand ausgelöst: Entfernungsdauer ≥ 50, kein Großer Todesmarkierungs-Schaden und kein Tod innerhalb 100 ms, kein Sterbliche Windung innerhalb ±10 ms |
| `incast:species:skill:in/out` | Buff-Anwendung auf Gegner | das Ziel der Spezies ist (nicht) in einem Zauber der Fertigkeit; Ende ist Beginn plus angekündigte Dauer plus 10 ms (Arkk: Breakbar misslungen oder gebrochen) |
| Ethereal Seals, `DhuumEtherealSealInteract` (-58) | Zauber von Spielern | Gadgets ohne Leben, Hitbox 16, ohne Bewegung, an einer der 7 Positionen (`Dhuum.HandleEtherealSeals`); die Interaktion ist ein Zauber der Fertigkeit -58, unterbrochen bei Abbruch oder bei einem Ende, das weder `Ended` noch `GadgetViaReset` ist |
| `PlayerCastEndMechanic` | 2 | Ende eines animierten Zaubers eines Spielers (Beginn plus Dauer; Qadim der Unvergleichliche: Flux-Disruptor aktiviert und deaktiviert) |
| `EnemySrcHealthDamageHitMechanic` | 2 | Treffer (kein Zustandsschaden) von Gegnern auf ein Ziel der Spezies (Desmina: Bombe trifft Desmina) |
| `PlayerCastStartMechanic` | 8 | Beginn eines animierten Zaubers eines Spielers (Zauber mit höchstens 1 ms fallen weg; negative Ids sind Interaktionen und Gesten, keine Zauber) |

Gegner sind die Ziele der Logik und die Trash-Mobs ihrer Spezies-Liste (`GetTrashMobsIDs`, schon in `ei-data/targets`). Die animierten Zauber werden wie `CombatEventFactory.CreateCastEvents` gepaart: ein Beginn mit dem nächsten Ende derselben Fertigkeit (weicht die Dauer um mehr als 10 ms von der Zeit zwischen den Datensätzen ab, zählt diese), ein Beginn ohne Ende dauert die erwartete Zeit, höchstens bis zum Beginn des nächsten Zaubers des Wirkenden plus 10 ms, ein Ende ohne Beginn nur, wenn der Zauber vor dem Log begann. Nur Logs mit den Datensätzen für Animationsbeginn und -ende (arcdps ab 2019) sind ausgewertet.

### Lambda-Prüfungen bekannter Form

Lambdas lassen sich nicht per Reflexion lesen. `node tools/gen/Extract-Checkers.js` liest die Deklarationen im C#-Quelltext (Klammern und Zeichenketten werden ausgewertet, kein vollständiger Parser) und schreibt `docs/phase7/mechanic-filters.tsv`: für jede Mechanik, die außer einer Prüfung nichts anfügt, die Form der Prüfung, falls bekannt. `Gen-Mechanics.ps1` verbindet beides über Logikklasse, Typ und Kurzname und nimmt nur Prüfungen auf, die der Typ auswerten kann:

| Prüfung | Typ | Bedeutung |
| --- | --- | --- |
| `nostab` (33) | Treffer auf Spieler | der Spieler hat 10 ms vorher keine Stabilität (Buff 1122, Simulation von `ei-buffs`, nur wenn eine Mechanik sie braucht) |
| `damage` (5) | Treffer auf Spieler | Schaden über 0 (Direktschaden `value`, Buff-Schaden `buff_dmg`) |
| `killed`, `downed`, `downedorkilled` (15) | beliebiges Schadensereignis auf Spieler | Ergebnis 8 (Todesstoß) oder 9 (Niedergang); anders als bei Treffern zählt jedes Ereignis mit der Fertigkeit |
| `dur>=n`, `dur>n`, `dur<n`, `dur<=n` (32) | Zauberende, Zauberbeginn von Gegnern | tatsächliche Dauer des Zaubers |
| `interrupted`, `notinterrupted` (6) | Zauberbeginn und -ende | Endedatensatz mit Aktivierung 4 (Abbruch) |
| `speciesbuff` (13) | Buff-Anwendung auf Gegner | das Ziel ist von der Spezies und hat einen Buff (nicht), `ServerDelayConstant` vor dem Ereignis (`To.IsSpecies(X) && [!]To.HasBuff(log, Buff, Time[ - Delay])`): Febe (Verkörperungen mit und ohne Stärkung), Soo-Won. Der Buff kommt aus der Simulation von `ei-buffs` für den Gegner (die Simulation läuft je Gegner und Buff einmal). Die mit Cerus auftauchenden permanenten Verkörperungen sind in C# eine eigene Spezies und zählen nicht als die normale |
| `sub:…:stab`, `sub:…:nostab` (19 Untermechaniken, 24 mit den Wiederholungen je Trigger) | Untermechanik von `WithStabilitySubMechanic` | die Untermechanik hat die Ereignisse der Mutter, bei denen der Spieler 10 ms vorher Stabilität hat (`stab`) oder nicht hat (`nostab`); eine ignorierte Mutter (`UsingIgnored`) erscheint nicht selbst. Untermechaniken mit eigenem Lambda (Bee, Tank Eaten) sind nicht portiert |
| `buff:id,has|no,delay,window` (6) | Treffer auf Spieler | der Spieler hat den Buff (nicht) zum Zeitpunkt des Treffers, `delay` ms davor, bei `window` > 0 irgendwann innerhalb von ± `window` ms (`To.HasBuff(log, Buff, Time[, Window])`): Orbs des Festenkonstrukts, Decimas Fluxlanze und Funkenaura. Zeitpunkt: Segment mit Beginn ≤ Zeit < Ende, im Fenster jede Überschneidung |
| `species:to=…&direct` (1) | Treffer aller Fertigkeiten (`PlayerSrcAllHealthDamageHitsMechanic`) | nur Direktschaden eines Spielers selbst auf eine Spezies (Kern des Festenkonstrukts). Der Orb-Stoß der Drachenleere trifft einen Gadget mit eigener negativer Kennung, die Rust nicht kennt; er ist nicht portiert. Negative Spezies-Kennungen kennt Rust nur für die permanenten Verkörperungen von Cerus (−53 bis −58) |
| `applied=n` (3) | Buff auf Spieler | angewendete Dauer genau n ms |
| `species:to=…`, `species:by=…` (37, davon 36 ausgewertet) | Treffer, Buff-Anwendung, Schaden, Buff-Entfernen | Spezies des Ziels (`To.IsSpecies`) oder der Quelle (`By`, `From`, `CreditedBy`, `CreditedFrom`, `IsAnySpecies`): die Spezies-IDs stammen aus dem Enum `TargetID` (`SpeciesIDs.cs`), die Spezies eines Agenten aus der Agententabelle (NPC: Profession, Gadget: untere 16 Bit). Beim Entfernen aller Stapel ist die Quelle des Datensatzes das Ziel und das Ziel des Datensatzes die Quelle. Der Besitzer von Dienern (`GetFinalMaster`) ist nicht aufgelöst; in den 103 Logs ist das nicht nötig |

### Erfolgsbedingungen

Die 58 `AchievementEligibilityMechanic` (je Erfolg ein Paar `.L` = verloren und `.K` = behalten) beruhen auf `ComputeAchievementEligibilityEvents` der Logik. Portiert ist die Vorlage, der die meisten folgen (`InsertAchievementEligibityEventAndRemovePhase`, `AddSuccessBasedAchievementEligibityEvents`): je Spieler, der im Kampf bekannt ist, der erste Verlust (Treffer einer Fertigkeit, Anwendung eines Buffs) im Kampf, sonst am Kampfende "verloren", wenn der Kampf scheiterte, sonst "behalten". Die Regeln stehen in `RULES` (`mechanics.rs`): Seelenloser Schrecken, Löwenhof, Kosmisches Observatorium (Herausforderungsmodus), Geisterrennen, Flüsternder Schatten, Kaineng (Test der Reflexe und Größter Widerstand, beide Herausforderungsmodus; Letzterer zählt umgekehrt, nur im Erfolg), Greer (Herausforderungsmodus), Drachenleere und Xunlai-Schrottplatz (Klarheit; Unverschlungen im Herausforderungsmodus). Die Kampfart kommt aus `encounter::challenge_mode` (`GetLogMode` von Kaineng, Observatorium, Febe, Greer, Decima und Xunlai; die Story-Karte von Xunlai fehlt). Der Erfolg des Kampfes kommt aus `encounter::log_end_detail`. Es wird ein Kampf je Log angenommen (Instanz-Logs mit mehreren Kämpfen sind nicht ausgewertet).

Mit eigener Rechnung portiert: Febe (Unbegrenzter Optimismus: Verzweiflungstreffer, Tod oder Despawn, sonst Tod oder Abbruch irgendwo im Kampf = verloren zu Kampfbeginn) und Decima (Dieser Käfer kann tanzen: zuerst Treffer des Leuchtzauns, dann Exponiert-Buff innerhalb von 10 ms nach Fluxlanzen- oder Donnerschaden, dann Tod, Despawn, Tod oder Abbruch im Kampf; die Reihenfolge der Quellen entscheidet, nicht die Zeit). Tod und Despawn kommen wie bei `Dead` und `DC` aus den Statusdatensätzen der Spieler.

Nicht portiert, weil sie eigene Berechnungen haben (mehrere Kämpfe, Buffs): Qadim (Abwechselnd), Sabir, Ura, Wächterhain und Nexus der Ewigkeit.

Die Abklingzeit (ICD) gilt nur im HTML, nicht im JSON, und wird deshalb nicht angewendet. Die Spielerliste ist wie in C# auf aktive Spieler beschränkt.

Noch ohne Auswertung: `SubMechanic` mit eigenem Lambda (8), `EnemyStatus` ohne Pyren (`Pyre.K`), die übrigen Effekt-Typen (`EnemyDstEffect` und andere) und kleinere Typen. Mit anderem Zusatz (Lambda anderer Form, Untermechanik usw.) sind noch rund 400 Einträge aller Typen, darunter die Erfolgsbedingungen ohne Vorlage (siehe oben); sie brauchen je Mechanik Code.

## Messung (103 Korpus-Logs)

Encounter-Mechaniken auf Spielern aus Daten: 1.703 Vergleiche (je Mechanik sortierte Liste aus Zeit und Spieler), **keine Abweichung**.

Mechaniken auf Gegnern: 235 Vergleiche der Zeiten, **keine Abweichung**; bei den Grün-Effekten der Drachenleere (`S.Green`, 2 Logs) benennt C# die Quellen nach Drache und Himmelsrichtung ("Jormag Green E"), Rust nennt sie "Environment" (nur die Namen, `mechanics (enemy names)`). Die Namen der Gegner entsprechen denen von C# (`enemy_names` in `mechanics.rs`): Gleichnamige Ziele werden wie `NumericallyRenameSpecies` mit einer Zahl versehen; danach folgen die Umbenennungen der Logiken, die sich aus dem Log ergeben (Cerus: "Empowered …" bei dem Buff beim Auftauchen und "… (Permanent)" für Verkörperungen, die mit Cerus auftauchen und eine eigene Zählung haben; Deimos: Dieb, Trunkenbold, Spieler; Greer: "Godspoil Greer" mit Ereg; Ura: "Ura, the Steamshrieker" oder "Godscream Ura" nach den Lebenspunkten, vor arcdps 2026-09-29 "Elite/Champion/Legendary" für die Adds; Ai: "Elemental Ai, Keeper of the Peak") und zuletzt der Rang aus den Agenten-Informationen ("Veteran ", "Elite ", "Champion ", "Legendary "; arcdps ab 2026-09-29). Nicht portiert: die dunkle Ai, die Instanz Sunqua Peak, die Namen der übrigen Logiken (Splitter, Herzen, Phasen-Ziele, Xera und andere) und die Gemeinschaftsfarben der Trash-Mobs.

Abdeckung (`mechanics (not produced)`): 0 Paare aus Log und Mechanik, die C# mit Ereignissen meldet, erzeugt Rust nicht mehr (vorher 18, davor 23, davor 31, davor 37, davor 43, davor 59, davor 65, davor 69, davor 72, davor 74, davor 78, davor 103, anfangs 264), darunter Untermechaniken mit Lambda, Effekt-Mechaniken mit Zusatz (Lambda, Lebensdauer), Spieler-Buff-Prüfungen, Quellen-Spezies mit Zusatz und Lambdas anderer Form.

Neu seit der Zielliste und den Statistiken (alle ohne Abweichung gemessen):

- **Schiebbare Leere-Verschmelzung** (Spezies -23, `HarvestTemple.EIEvtcParse`): ein Leere-Verschmelzungs-Agent, der Void Shell anwendet, hat diese Spezies; damit läuft `Orb Push` (zwei Logs, über 1.200 Ereignisse).
- **Gegner-an-Gegner-Buff** (`EnemySrcEnemyDstBuffApply`, Greer): je ein Ereignis für die Quelle (über ihren Herrn, `CreditedBy`) und das Ziel.
- **Spieler-Schaden** (`PlayerSrcHealthDamage`, jeder Schadensdatensatz mit dem Fertigkeits-Id) und **Spieler-an-Spieler-Buff** (`PlayerSrcPlayerDstBuffApply`, Dhuum-Fesseln: ein Ereignis für Quelle und Ziel).
- **Mehrere fehlende Buffs** (`TargetNoBuffs`, Matthias Blutschild: `!To.HasBuff(A) && !To.HasBuff(B)` mit gleicher Vorlaufzeit).
- **Zeitbegrenzer** auf den Kampfbeginn (`Filter::Clamped`, `Math.Max(encounterPhase.Start, time)` bei Buff-Anwendungen auf Spieler: Schleimling, Ura-Splitter und die Mursaat-Aktionen).
- **Entfernen aller Stapel durch einen Spieler** ohne Prüfung (Mursaat-Aufseher, `Dispel`).

Gelöst ist der Filter auf das Lebensprozent des Ziels (`GetCurrentHealthPercent`: Wert der letzten Aktualisierung bis zum Zeitpunkt, davor der erste, ohne Aktualisierung -1; Festenkonstrukt `M.B.#`, beide Formen des Lambdas, 246 Gegner-Vergleiche ohne Abweichung).

Gelöst ist die "ist tot"-Prüfung (`!To.IsDead(t - 10, t + 10)`: ein Totsegment des Halters, vom Tod bis zum nächsten Statussatz, schneidet das Fenster; Vloxx `Emp.L` und `Emp.R`, 247 Gegner-Vergleiche ohne Abweichung).

Gelöst sind die Geschoss-Mechaniken (`EnemySrcMissile`: Erzeugung, Starts über die Verfolgungsnummer, `UsingReflected` und `UsingNotReflected` als Start auf die eigene Quelle außer dem ersten; Matthias `N.Refl.Shards`, Vloxx `Asp.OrbGen`, Cairn `Refl.KB`; 250 Gegner-Vergleiche ohne Abweichung).

Gelöst sind die Geysire von Ura (`FindGeysers`: Gadgets mit der Marker-GUID werden -93, mit dem Spawn-Effekt -62, mit dem Buff Verhärtete Kruste -63, übrige mit 448.200 Leben und Hitbox über 100 -62; jeder Schritt nimmt nur Gadgets ohne Spezies), dazu die Artenprüfung beim Entfernen aller Stapel (`Dispel.Sulf`, `Dispel.Titn`, `Dispel.Toxc`) und der Atempunkt-Schaden des Spielers (`Titn.BrkDmg`, `Toxc.BrkDmg`); 1.740 Encounter-Vergleiche ohne Abweichung.

Gelöst sind drei Lambda-Formen: die Spezies des Ziels, solange ein Spieler vom Echo gehalten wird (`EchoBreakbarMechanicChecker`: Dhuum `Echo.BrkDmg`, `Echo.BrkCndApp1` und `Echo.BrkCndApp2`), das Befreien ohne Tod des Spielers im Umkreis von 150 ms (`F Echo`) und der Ausschluss späterer Anfangsanwendungen nach dem ersten Buff-Ereignis des Ziels (`Mess Fix`); dazu zählt bei Buffs, die ein Spieler anwendet, jetzt wie in C# (`CreditedBy`) der Herr einer Dienerin. 1.750 Encounter-Vergleiche ohne Abweichung.

Gelöst sind außerdem: Kela (Untermechaniken `Bee.First` und `Bee.Cntmntd` über `IsFirstBee`, Fressen von Krokodil, Artefakt und Spielern über `EnemySrcHealthDamage` mit `ArcDPSGenericKill`, dazu `Player Eaten`; die Tötung ohne Quelle gehört wie in `OverrideGenericKillAmbushKillingBlows` der Kela, die zur gleichen Zeit da ist), Matthias (`Icy KD` und `KD` mit fehlender Stabilität plus Dauer, `CC.End` und `CC.Fail` über die Opferung ohne Tod des Spielers, `Refl.Jump Shards` mit Dienern); 1.768 Encounter- und 254 Gegner-Vergleiche ohne Abweichung.

Gelöst sind zwei Achievements ohne Standardregel: Sabir, Charged Winds (Treffer durch Electrospark) und Qadim, Taking Turns (Tod des Spielers, Tod über den ganzen Kampf oder die Prüfung `CustomCheckTakingTurns`: ein Spieler, der eine Lampe zweimal betritt, bevor er sie über die Kraft der Lampe verlässt; Betreten heißt eine Position über -250 in der Lebenszeit der Lampe; die Lampen kommen aus dem Marker, der Test gilt für alle Spieler und trifft dann alle); 1.776 Encounter-Vergleiche ohne Abweichung.

Nicht gelöst und deshalb weiter in der Abdeckungsliste: Geschossen mit Zusatz (Matthias `Refl.Jump Shards`), mit Zusatzcode im Lambda (Dhuum `Mess Fix`, Echos) und die Entschlossenheit von Qadim, die als Statusmechanik läuft (`Pyre.*.K`).

Allgemeine Mechaniken:

14 Mechaniken je Log, 1.442 Vergleiche (sortierte Liste aus Zeit und Spieler), **0 Abweichungen**:

- **Lckt:** die drei früheren Abweichungen (Faultierion, Matthias zweimal) kamen daher, dass Rust die Sperren während der Verwandlung oder Opferung dem Spieler zuordnete; seit der Umleitung auf den Stellvertreter (`special::redirect_incoming_damage`) stimmen sie.

Die früheren DC-Abweichungen (Arkk, Kela, McLeod) waren keine künstlichen Ereignisse: es sind Despawn-Datensätze ohne Adresse, die C# über die Instanz-ID zuordnet.

Nicht nachgebildet: die Reihenfolge der Spielerliste von C# (nach Untergruppe, innerhalb der Gruppe nach Agentenreihenfolge, nicht nach Namen); sie wirkt nur bei Spielern mit nicht überlappenden Anwesenheitszeiten.

## Nicht portiert

- Die encounterspezifischen Mechaniken mit Zusatz und die Typen ohne Auswertung (siehe oben).
- Untermechaniken (Stabilität), Gewichte, interne Abklingzeiten, Zeitbegrenzer.
