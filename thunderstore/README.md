# Reflash - the Schedule I phone, on your phone

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/reflash](https://support.doodesch.de/reflash).

> ⚠️ **A required mod is missing on Thunderstore?** Thunderstore sometimes takes one of my library mods off its listing, and then r2modman and Gale can't install it. Get it from Nexus Mods or GitHub instead and put the DLL into the `Mods` folder of your profile. Stuck? Ask in the [Discord](https://mods.doodesch.de).
>
> - **Sideload:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2360) · [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Sideload/releases/latest)

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2879) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Reflash/releases/latest).

The seven apps on the in game phone, rebuilt as web pages and served to the phone in your pocket. Open
Connect, scan the code, and messages, the map, deliveries, products, dealers, contacts and the journal are on
a second screen - same save, same moment, while the game keeps the whole monitor.

**[Source + docs](https://github.com/DooDesch-Mods/ScheduleOne-Reflash)** · **[Sideload](https://thunderstore.io/c/schedule-i/p/DooDesch/Sideload/)** · **[Support](https://support.doodesch.de/reflash)**

![Reflash: Connect asking to allow a phone, and the Android app live](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Reflash/main/docs/img/header.jpg)

[![MLVScan Reflash.dll](https://mlvscan.com/attestations/att_6T3ZTm9HRRmYBYTnKTLSyRj9/badge.svg)](https://mlvscan.com/attestations/att_6T3ZTm9HRRmYBYTnKTLSyRj9)

![Version](https://img.shields.io/badge/version-1.2.1-blue)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/reflash.svg)](https://polyfill.doomods.com/mod/reflash)

## How to use it

1. Open **Connect** on the in game phone and press **Turn on**.
2. Scan the QR code with your phone camera.
3. That is it. Your phone is showing the phone.

The address is printed under the code as text too, for when a QR code across a room will not read.

**Android app:** [get Reflash - S1 mod companion on Google Play](https://play.google.com/store/apps/details?id=de.doodesch.reflash). It finds your game on the Wi-Fi, you tap
**Allow** in Connect once, and it gets back in by itself after a game restart.

## What is on the second screen

- **Messages** - every conversation, the thread, the replies, and the deal window with its clock.
- **Map** - the real map picture with the pins on it, dragged with a finger, pinched to zoom.
- **Deliveries** - the shops, their stock and prices, and an order you can place from the sofa.
- **Products** - your products, their effects in the game's own colours, and what they list for.
- **Dealers** - who you recruited, their region, their cut and how full their hands are.
- **Contacts** - the relationship graph, and a customer's standards, dependence and orders.
- **Journal** - the quests the game would show you, with their steps.

Every number is read from the same place the game's own screen reads it, and every action goes through the
same server call, so an order placed from the sofa is an order, and co-op sees it the way it always did.

## The in game phone stays the way it is

Reflash adds one icon and changes nothing else. The seven icons on the in game phone still open the game's
own screens.

That is the plan, not a limitation. These screens are new, and a phone you are holding is a better place to
find out what is wrong with them than the phone you rely on to play. They will move onto the in game phone
one at a time, as each one earns it.

If you want them there now, the Connect app has a switch: **Use these apps here too**. No restart, and the
same switch puts the originals back.

## Screenshots

![Home screen, a customer thread and the delivery shops](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Reflash/main/docs/img/apps.jpg)
![The Android app: live, waiting for the game, demo](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Reflash/main/docs/img/android.jpg)

## Before you install

- Needs **[Sideload](https://thunderstore.io/c/schedule-i/p/DooDesch/Sideload/)** `1.37.0` or newer. A mod
  manager installs it with this one.
- Your phone can be on any network. On mobile data or another Wi-Fi it connects through
  `relay.doodesch.de`, end to end encrypted. **Same Wi-Fi only** in Connect turns that off.
- In Same Wi-Fi only mode, Windows Firewall is the usual reason a phone cannot reach it. Allow the game on
  private networks.
- The companion is off until you press the button in Connect, and nothing can use it without the code on
  screen or your **Allow**. Installing the mod opens no port.

## Settings

`UserData/MelonPreferences.cfg`, section `Reflash_01_Main`. You should not need to open it.

| Setting | Default | What it does |
|---|---|---|
| `ReplaceVanillaApps` | `false` | Whether the in game icons open the Reflash apps. The Connect app switches this without a restart. |
| `Companion` | `false` | Whether the server runs. Turning it on in Connect sets this, so it comes back next session. |
| `CompanionPort` | `6180` | The TCP port. Change it only if something else has that one. |
| `Relay` | `true` | Whether a phone on another network can connect through `relay.doodesch.de`. |

MIT licensed. Built on [Sideload](https://github.com/DooDesch-Mods/ScheduleOne-Sideload).

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).

If you have fun with it, a like on the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/Reflash/) really helps other people find it (thumbs up next to Download, you need to be logged in) - ty either way, and lemme know if anything breaks or you've got ideas
