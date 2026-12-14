<h1 align="center">Warband Chronicle</h1>

<p align="center"><em>A free companion for Mount &amp; Blade: Warband that keeps a history of your campaign.</em></p>

<p align="center"><strong><a href="https://kotchuashvili.com/projects/warband-chronicle/">Download for Windows</a></strong> · <a href="https://www.patreon.com/Strelok933">Support on Patreon</a></p>

Import a save to start your journal. Add another to see how your company, your fortune and the kingdoms of Calradia have changed. You can turn back to any recorded day or unfold the Atlas and watch the borders move.

[![The Atlas of Calradia showing changes of allegiance in a fictional campaign](docs/screenshots/atlas.png)](docs/screenshots/atlas.png)

[Watch five fictional saves on the Atlas](docs/screenshots/atlas-playback.gif) · [Read the player’s guide](docs/player-guide.md) · [Frequently asked questions](docs/faq.md)

For **Warband Native 1.174** on **64-bit Windows**. Your original saves stay untouched. Choose **How it works** or press **F1** in the journal for illustrated offline help.

The previews use fictional records. In your campaign, the Atlas places settlements at their recorded locations and estimates borders. A change between two saves tells you who took control, but it cannot tell you how or exactly when.

## What can I do?

- **Chronicle** — Revisit a save, add a personal note or find the first time your journal recorded a milestone.
- **Character** — Follow your skills, experience, renown and honour.
- **Army** — Review troops, prisoners and weekly pay. Check morale and estimate how long your food will last.
- **Treasury** — Follow your balance and see how many weeks of wages you can afford.
- **Realm** — Follow wars and truces, look up lords and compare their holdings in the Royal Council.
- **Atlas of Calradia** — Select a settlement, see who holds it and replay changes on one timeline.
- **Quests** — Check objectives and revisit recorded outcomes.
- **Exports** — Make a printable campaign book, save a text history or create a picture to share.

## Getting started

Get the published ZIP and its matching checksum from the [project page](https://kotchuashvili.com/projects/warband-chronicle/). The Windows beta is unsigned. It includes the .NET runtime and needs no installer, account or administrator access in normal use.

1. Extract the Windows x64 ZIP and double-click **WarbandChronicle.exe**.
2. Choose **Find my saves**, or try **Explore an example campaign** without a save.
3. Select a **Warband Native 1.174** single-player save, check the details and choose **Open this campaign**.
4. Import another save when you’re ready. If you reloaded an older game, choose the entry you continued from to keep both timelines.

Chronicle looks for your saves and Native files automatically. You can also choose the folders yourself. Mods, older versions and other operating systems are outside the supported configuration.

## What happens to my saves?

Chronicle reads your saves without changing them or accessing game memory. History stays in local application data on your PC. The app works offline, with no ads or telemetry.

**Automatic recording is optional.** Choose it in Settings and keep Chronicle running. Captured saves wait for confirmation by default. Closing to the notification area can keep Chronicle running. **Exit Chronicle** stops recording. Automatic continuation of a chosen slot can miss a reload. Rapid overwrites can leave gaps.

**Recovery copies are a separate option.** Enable backups and choose a local folder with enough space. Chronicle can verify a copy and export it to a safe location. The journal alone cannot restore your game.

## Screenshots

These screenshots show the desktop app with a fictional campaign. Select any image to see it at full size.

| Chronicle | Character | Army |
| :---: | :---: | :---: |
| [![Campaign timeline and company ledger](docs/screenshots/chronicle.jpg)](docs/screenshots/chronicle.jpg) | [![Character attributes, standing and experience](docs/screenshots/character.jpg)](docs/screenshots/character.jpg) | [![Company roll, weekly pay and prisoners](docs/screenshots/army.jpg)](docs/screenshots/army.jpg) |
| **Treasury** | **Realm** | **Quests** |
| [![Denars and wages over five saves](docs/screenshots/treasury.jpg)](docs/screenshots/treasury.jpg) | [![Diplomatic relations among six kingdoms](docs/screenshots/realm.jpg)](docs/screenshots/realm.jpg) | [![Active objectives and a completed quest](docs/screenshots/quests.jpg)](docs/screenshots/quests.jpg) |

| Morale | Royal Council |
| :---: | :---: |
| [![Company morale in the fictional example](docs/screenshots/morale.png)](docs/screenshots/morale.png) | [![Comparing vassals in the fictional kingdom](docs/screenshots/council.png)](docs/screenshots/council.png) |

## Source and license

You can study, change and share the original Warband Chronicle code, documentation, crest and in-app guide illustrations under the [GNU GPL version 3 only](LICENSE) (`GPL-3.0-only`). They come without warranty. See the [copyright notice](NOTICE), [source and build instructions](docs/source.md), [third-party notices](tools/Windows-Notices.txt) and [art and font credits](Desktop/Assets/SOURCES.md).

The [beta.4 release](https://github.com/rraattiii/WARBAND-CHRONICLE/releases/tag/v0.9.0-beta.4) pairs the Windows ZIP with its checksum and source. A GitHub build attestation lets you check where the ZIP was built. The Windows executable is unsigned.

## Support development

I make free tools for people who still enjoy older games. If you enjoy Warband Chronicle and would like to support my future projects, you can find me on [Patreon](https://www.patreon.com/Strelok933). Everything I make will remain free.

---

Warband Chronicle is an unofficial companion for Mount & Blade: Warband.

[Technical guide](docs/technical-guide.md) · [Release procedure](docs/release.md) · [Art and font credits](Desktop/Assets/SOURCES.md)
