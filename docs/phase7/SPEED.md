# Geschwindigkeit: Rust-Core gegen C#, Stand 2026-11-27

Gemessen auf demselben Rechner wie die Baseline (Windows 11, 24 logische Kerne), 103 Korpus-Logs, Branch `phase1-ingest`.

- **Rust:** `ei-parity --bench` (Release). Misst je Log vier getrennte Aufrufe (Metadaten, Buffs, Schaden samt Statistik, Graphen, Zielliste, Mechaniken, Kampfzeit); jeder liest das Log neu ein. Das Einlesen und Filtern der Datensätze kostet insgesamt nur rund 0,5 s, die vierfache Einlesung fällt also kaum ins Gewicht. Drei Läufe streuen um unter 2 %.
- **C#:** `GW2EIParserReference` über `tools/phase0/Invoke-Corpus.ps1`, ein Prozess je Log, volle Pipeline mit Mechaniken, Schadensmodifikatoren, Combat Replay und JSON-Ausgabe (Wall: mit Prozessstart und rund 220 ms zum Laden der API-Dateien). Neuer Lauf `speed-recheck-1` (Rohdaten `D:\_Projekte\GW2EI-Phase0\results`); er liegt 1,6 % über der Baseline von Phase 0.4 und bestätigt damit das Messband der Maschine.

| Messgröße | C# Baseline (Phase 0.4) | C# neu | Rust Phase 6.5 (24.11.) | Rust jetzt | Rust jetzt, mit Zwischenspeicher |
| --- | ---: | ---: | ---: | ---: | ---: |
| Summe | 298,8 s | 303,7 s | 37 s | 57,5 s | **54,6 s** |
| Median | 2.793 ms | 2.877 ms | 173 ms | 272 ms | **281 ms** |
| P90 | 4.490 ms | 5.239 ms | 426 ms | 824 ms | **787 ms** |
| Maximum | 7.598 ms | 8.066 ms | 4,9 s | 8,8 s | **6,3 s** |

**Verhältnis C# zu Rust (Wall gegen Messlauf):** Summe 8,1 (Phase 6.5) auf **5,6**, Median 16 auf **10**. Gegen die reine Rechenzeit von C# (`Total` ohne Prozessstart und API-Laden, 271 s) liegt die Summe bei 5,0.

Der Vorsprung ist also **kleiner geworden, aber weit über dem Abbruchwert von Faktor 2** (Plan 6.5). Dabei rechnet Rust inzwischen deutlich mehr als im November (Zielliste, Phasen, Mechaniken, Datensätze ohne Adresse, Diener, Umleitungen), C# unverändert alles.

## Wohin die Zeit geht (Summe über 103 Logs)

| Teil | Phase 6.5 | jetzt | mit Zwischenspeicher |
| --- | ---: | ---: | ---: |
| Metadaten | 1,1 s | 0,9 s | 0,9 s |
| Buffs (Simulation aller Spieler) | 28,3 s | 24,6 s | 24,6 s |
| Schaden, Statistik, Graphen, **Mechaniken** | 4,7 s | 26,0 s | 22,9 s |
| Zielliste, Phasen, Kampfzeit | 2,9 s | 6,0 s | 6,1 s |

Der Zuwachs steckt fast ganz bei den **Mechaniken**: 20 von 26 s im Schadensteil (Stufenmessung mit Zeitnahmen in `analyze_damage`; Statistikblöcke und Graphen brauchen nur 1,8 s, die Zuordnung von Datensätzen ohne Adresse 0,6 s, die Diener 1,1 s, die Zielliste 0,9 s). Die Mechaniken fragen für Stabilität und Buff-Prüfungen die Buff-Verläufe ab, und dafür läuft die Simulation noch einmal je Agent. Die Simulation je Agent wird jetzt nur einmal für alle Buffs gerechnet statt je Abfrage (3 s Gewinn, Maximum von 8,8 auf 6,3 s). Der große Rest ist die doppelte Simulation (einmal für die Buff-Auswertung, einmal für die Mechaniken); gemeinsame Nutzung ist der nächste Hebel, aber noch nicht gebaut.

## Einschränkungen

- Der Rust-Messlauf liefert nicht das JSON und rechnet weder Schadensmodifikatoren noch Combat Replay; C# erzeugt beides. Die Zahlen sind keine Prognose für den vollständigen Core.
- Kein Prozessstart und kein Laden der API-Dateien im Rust-Lauf; die Wall-Werte von C# enthalten rund 350 ms je Prozess dafür. Vergleichbarer ist deshalb das Verhältnis zu `Total` (5,0).
- Speicher wurde nicht neu gemessen.
