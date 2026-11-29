# Valheim Realms

A Valheim mod by **Engaged Productions**: Warband Halls, mercenary recruits and squads.

## Features
- **Warband Hall**: build a Warband Table in a hall with a roof, a fire, a weapon rack or armor stand and 4 seats. A recruiter takes their place behind the table.
- **Hire mercenaries** from the recruiter: 150 Coins each, up to 5 per player (checked by the server).
- **Every mercenary is unique**: random weapon, mix-and-match armor, Norse name and look.
- **Warband menu (F7)**: follow / stay / dismiss, see where everyone is.
- **Sell warriors back**: at a recruiter, sell a warrior for a discounted refund (50% by default, `SellRefundPercent`).
- **Boats**: your warband boards and rides with you.
- Squad members speak (text over their heads).

## Install
Use the **Valheim Realms Launcher** (Install / Update), or manually put `ValheimRealms.dll` from the latest
[release](../../releases/latest) into `BepInEx/plugins/EngagedProductions-ValheimRealms/`.
Requires [BepInExPack_Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) and
[Jotunn](https://thunderstore.io/c/valheim/p/ValheimModding/Jotunn/). Everyone on a server needs the same version.

## Building
Releases are built automatically by GitHub Actions (`.github/workflows/build-release.yml`).
To build locally: copy `Environment.props.example` to `Environment.props`, set your paths, then `dotnet build -c Release`.
