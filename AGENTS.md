# Agent Instructions — `qol-craft-planet-crafter`

## Verification Gates (Run the Right Speed)

| Moment | Command | What it runs / What it does *not* cover |
|---|---|---|
| After every edit | `make verify-and-fix` | Auto-formats C# (`dotnet format`) and runs the fast linked pure-logic NUnit suite (`dotnet test`). Does **not** build engine hooks, package zip, or run the game. |
| Before done / PR | `make verify` | Format check (`--verify-no-changes`), pure-logic tests, `Release` plugin build with `-warnaserror` against local game DLLs, and POSIX zip packaging + hygiene check. |
| Local install | `make install` | Extracts the packaged zip from `dist/` into `$PLANET_CRAFTER_PATH/BepInEx/plugins/QolCraftPlanetCrafter/`. |

## Onboarding & Skills

- Cross-game QoL mod engineering discipline (pinned revision):
  [`qol-mod-engineering/SKILL.md`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/.agents/skills/qol-mod-engineering/SKILL.md)
- Repo-local verified engine quirks for *The Planet Crafter*:
  [`.agents/skills/planet-crafter-mod-development/SKILL.md`](.agents/skills/planet-crafter-mod-development/SKILL.md)

## Repository Invariants

- **Pure logic stays engine-free:** Everything under `src/QolCraftPlanetCrafter/Logic/` must compile with zero Unity, BepInEx, Netcode, or `SpaceCraft` references and remain linked directly into `tests/QolCraftPlanetCrafter.Tests/`.
- **Tier 1 Vanilla+ boundary:** Quick Deposit preserves vanilla item rules, reach, wall blocking, progression, and save format. Never write custom serialized data into game saves.
- **Server-authoritative co-op & vanilla-peer safety:** Never initiate custom network messages from the host before an opt-in client `Hello`. Batch native `DirtyInventory` broadcasts once per modified inventory.
- **No proprietary artifacts:** Never commit game DLLs, BepInEx binaries, or decompiled output; never bundle game DLLs into release zips.
- **Honest verification:** Classify every claim in `docs/Testing.md` accurately — never treat build or pure-logic test passes as live co-op proof.
