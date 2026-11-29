# Valheim Realms

A Valheim mod by **Engaged Productions**: Warband Halls, mercenary recruits, squads and guilds.

## Features
- **Warband Hall**: build a Warband Table in a hall with a roof, a fire, a weapon rack or armor stand and 4 seats. A recruiter takes their place behind the table.
- **Hire mercenaries** from the recruiter: 150 Coins each, up to 5 per player (checked by the server).
- **Every mercenary is unique**: random weapon, mix-and-match armor, Norse name and look.
- **Warband menu (F7)**: follow / stay / dismiss, see where everyone is.
- **Sell warriors back**: at a recruiter, sell a warrior for a discounted refund (50% by default, `SellRefundPercent`).
- **Boats**: your warband boards and rides with you.
- Squad members speak (text over their heads).
- **Guilds**: create a free guild with a name, colour and banner. Open guilds anyone can join, or invite-only private guilds.
- **Guild Door**: a build piece that only your guild's members (and its builder) can open.
- **Guild Banner**: a holdable banner in your guild's colours and design.

## Guilds
Open the guild window with **G** (configurable under `Guilds > GuildMenuKey`) or the **Guild** button in the
Warband menu (F7).

- **Create** a guild for free: pick a name (3–24 characters), one of 12 colours and one of 11 banner designs.
  You become the leader and can invite players, change the colour/banner, kick members or disband.
- **Join** an open guild from the list, or join any guild by its exact name. Private guilds are hidden from
  the list and only appear to invited players. One guild per player: leave before joining another.
- **Switch guilds** by leaving your current one and joining another. If the leader leaves, leadership passes
  to the next member.
- Guild data is server-authoritative and saved per world at
  `BepInEx/config/ValheimRealms/guilds-<worldname>.json`.

### Guild Door
Build a **Guild Door** (Hammer > Building, needs a workbench) while you are in a guild. It locks to the guild
that built it, and only that guild's members can open it — the builder can always open it too. Hover text shows
which guild it belongs to. If no guild list has arrived yet, the door stays open so nobody gets trapped.

### Guild Banner
Craft a **Guild Banner** at a workbench, or use the console command `ep_banner` to get one directly. Equip it
to carry a banner in your guild's colour and design. It updates automatically when your guild changes colour or
banner.


## Install
Use the **Valheim Realms Launcher** (Install / Update), or manually put `ValheimRealms.dll` from the latest
[release](../../releases/latest) into `BepInEx/plugins/EngagedProductions-ValheimRealms/`.
Requires [BepInExPack_Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) and
[Jotunn](https://thunderstore.io/c/valheim/p/ValheimModding/Jotunn/). Everyone on a server needs the same version.

## Building
Releases are built automatically by GitHub Actions (`.github/workflows/build-release.yml`).
To build locally: copy `Environment.props.example` to `Environment.props`, set your paths, then `dotnet build -c Release`.
