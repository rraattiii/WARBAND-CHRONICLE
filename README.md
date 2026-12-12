<h1 align="center">Warband Chronicle</h1>

<p align="center"><em>A free campaign companion for Mount &amp; Blade: Warband.</em></p>

<p align="center">
  <strong><a href="#how-to-use">Download for Windows</a></strong> ·
  <a href="https://www.patreon.com/cw/Strelok933">Support on Patreon</a>
  <br>
  <em>Coming soon — currently in development.</em>
</p>

[![Warband Chronicle showing twelve new recruits and the changes in wages, gold and experience between two saves](docs/screenshots/chronicle.jpg)](docs/screenshots/chronicle.jpg)

## What can it do?

Import a save after each session to build a journal of your travels through Calradia. Pick any entry to see what changed since the previous save.

- **Chronicle** — Relive your campaign one save at a time.
- **Character** — Follow your level, skills, renown and honour.
- **Army** — Track soldiers, wounded troops, prisoners and weekly wages.
- **Treasury** — See how your wealth changes and how long you can pay your company.
- **Nobility** — Find out which lords like or dislike you and how their opinions change.
- **Diplomacy** — Follow wars, truces and peace between kingdoms.
- **Settlements** — Look up towns, castles and villages, see who holds them and follow your own fiefs.
- **Atlas of Calradia** — Watch the borders shift as you move between recorded saves.
- **Quests** — Check current objectives and revisit completed quests.

## Atlas of Calradia

Open **Realm → Atlas** to unfold the map at the selected journal entry. Choose a settlement to see its kingdom and its holder. **Play** steps through the saves on your chosen timeline. **Back to book** returns you to the same record.

[![Fictional campaign showing seven settlements changing kingdoms in the Atlas of Calradia](docs/screenshots/atlas.png)](docs/screenshots/atlas.png)

*This preview uses fictional settlements, terrain and campaign records.* In your campaign, Chronicle estimates borders from nearby settlements. Each save tells you who held a place at that moment. The map cannot show when or how it changed hands between saves.

## How to use

The first Windows download will appear on the [Releases page](https://github.com/rraattiii/WARBAND-CHRONICLE/releases). You’ll need **64-bit Windows** and a single-player save from **Warband Native 1.174**. Mods are currently unsupported.

1. Download **WarbandChronicle-win-x64.zip** from Releases.
2. Right-click the ZIP and choose **Extract All**.
3. Open the extracted folder and double-click **WarbandChronicle.exe**.
4. Choose **Import Save**, select your campaign’s `.sav` file and confirm the import.
5. Start exploring. Select an entry on the left to revisit an earlier save.

Chronicle looks for your save folder and the game’s Native files automatically. If it misses either one, use **Select save** or **Native folder** to browse to it.

<details>
<summary>Where are my saves and game files?</summary>

- **Saves** usually live in `Documents\Mount&Blade Warband Savegames\Native`.
- **Native files** are in `MountBlade Warband\Modules\Native` inside your game installation. Select the folder that contains `module.ini`.

</details>

The ZIP includes the .NET runtime. You can run it without an installer, command line or GitHub account. Normal use requires no administrator permissions.

## Is it safe?

- Chronicle reads your saves without changing them.
- It never accesses game memory.
- Your campaign history stays on your computer.
- The app works offline without an account.
- It’s completely free, with no ads or telemetry.

## Screenshots

These screenshots show the desktop app with a fictional campaign. Select any image to see it at full size.

| Chronicle | Character | Army |
| :---: | :---: | :---: |
| [![Campaign timeline and company ledger](docs/screenshots/chronicle.jpg)](docs/screenshots/chronicle.jpg) | [![Character attributes, standing and experience](docs/screenshots/character.jpg)](docs/screenshots/character.jpg) | [![Company roll, weekly pay and prisoners](docs/screenshots/army.jpg)](docs/screenshots/army.jpg) |
| **Treasury** | **Realm** | **Quests** |
| [![Denars and wages over five saves](docs/screenshots/treasury.jpg)](docs/screenshots/treasury.jpg) | [![Diplomatic relations among six kingdoms](docs/screenshots/realm.jpg)](docs/screenshots/realm.jpg) | [![Active objectives and a completed quest](docs/screenshots/quests.jpg)](docs/screenshots/quests.jpg) |

## Support development

Warband Chronicle is free and will remain free. If you’d like to support my work and future projects, you can join my [Patreon](https://www.patreon.com/cw/Strelok933).

---

Warband Chronicle is an unofficial companion for Mount & Blade: Warband.

[Technical guide](docs/technical-guide.md) · [Art and font credits](Desktop/Assets/SOURCES.md)
