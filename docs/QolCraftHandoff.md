# `qol-craft` Handoff Package & Decision Tally (Attempt #1 — The Planet Crafter)

> **Purpose:** Complete, evidence-backed handoff of every engineering lesson, architecture refinement, and design conflict discovered during Attempt #1 (`kinggs/qol-craft-planet-crafter-try1-gemini`, commits `1a649bf` → `a5aa85c`) against `kinggs/qol-craft` (`27f6a8f7b1859576ae07e2787069653e80ce703e`).
>
> **How to use:** Open a fresh coding-agent session inside `../qol-craft` (respecting the single-repo session boundary), resolve Kenny's rulings in **Section 1**, and apply the surgical file-by-file change plan in **Section 2**.

---

## 1. Decision Tally (ALL APPROVED by Kenny on 2026-12-10)

Every item below was identified by comparing our Attempt #1 findings line-by-line against `../qol-craft`. **Kenny approved all 6 recommended rulings (D1–D6) plus `catalog/reference-implementations.md` on 2026-12-10** ("Love all your recommendations. Lets go with that.").

| # | Conflict / Question | Current `qol-craft` State | Attempt #1 Finding | Recommended Ruling |
|---|---|---|---|---|
| **D1** | **`STO-5` Restock model & Tier boundary** | [`catalog/qol-catalog.md:43`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/catalog/qol-catalog.md#L43) defines `STO-5` as *"optional sibling key... pulls matching items only up to the stack cap of stacks already in your inventory. **Never fills empty inventory slots.**"* | Non-stacking games (*Planet Crafter*) make stack-only top-off impossible, and even in stacking games running down to `0` breaks stack-only top-off. A single bidirectional hotkey (`G`) running **Phase 1 Deposit → Phase 2 Target-Stock Restock** (highest quality first) worked seamlessly in live play (`0.14–0.69 ms`). | **Evolve `STO-5` into Bidirectional Target-Stock Restock** inside **Tier 1** (supports both stack top-off and empty-slot pulls up to explicit targets, unified with `STO-4` or sibling key, `RestockEnabled` toggleable). Keep *mid-action auto-refill hand while fighting/building* in Tier 2. *(Alternative: keep `STO-5` stack-only and add `STO-7`.)* |
| **D2** | **Line-of-Sight (LOS) & Reach Ceiling in Tier 1** | [`catalog/qol-catalog.md:48`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/catalog/qol-catalog.md#L48) requires enforcing *"vanilla reach, **wall interaction** and progression rules"*; line 96 puts *"Global / Unlimited-Range Storage Pulls"* in Tier 2. | Strict wall raycasting felt frustrating even around a corner in the same base, and vanilla `MachineAutoCrafter` uses a `20m` sphere with **zero wall blocking**. `10m` missed Kenny's own storage lockers (`11.2–12.9m` away); `20m` default + `1–100m` host/personal slider felt right and stayed `< 0.7 ms`. | **Match default reach & LOS to the game's vanilla base-automation scale** (`20m` sphere, `RequireLineOfSight = false` default, opt-in `true` for strict hosts). Define **base-scale finite radius** (`1–100m` host-capped) as Tier 1 and **unlimited / cross-map / cross-planet** as Tier 2. |
| **D3** | **Asymmetric Pull from Output-Only Producers** | [`catalog/qol-catalog.md:42-44`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/catalog/qol-catalog.md#L42-L44) only models uniform "communal storage / chests". | Pulling Water from `MachineGenerator` (Water Collectors) and `MachineAutoCrafter` — while **never** pushing into them and **never** touching seed/input machines (`MachineGrowerBase`, `MachineConvertRecipe`) — felt natural and keeps collectors unblocked when drained before equal-quality lockers. Same applies to Raft Water Purifiers and crafting output buffers. | **Add 3-role Asymmetric Container Classification** (`Excluded`, `CommunalStorage` [Push+Pull], `ProducerOutput` [Pull-Only]) to `catalog/qol-catalog.md` & `architecture/multiplayer-patterns.md`, with `PullFromProducers` **ON by default in Tier 1** (toggleable by host & player). |
| **D4** | **`qol-craft` Stage 0 → Stage 1 Status** | [`README.md:13-21, 99`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/README.md#L13-L21) still says *"Stage 0 (Pre-Mod #1) — No greenfield mod has been built yet"* and lists *The Planet Crafter* as `*(planned)*`. | Attempt #1 (`try1-gemini`) is live solo-verified through `v2.206`, but **live co-op is still unverified**, and Kenny intentionally kept `qol-craft-planet-crafter` free for future multi-agent runs. | **Update `README.md` to Stage 1 (In Progress — Attempt #1 Solo-Verified, Co-op Pending)**, link `try1-gemini` explicitly as an experimental dry run, and store harvested notes in `field-notes/planet-crafter-try1.md`. *(Alternative: stay Stage 0 until a live co-op pass completes.)* |
| **D5** | **Scope of Skill vs. Playbook Promotion** | [`AGENTS.md:29`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/AGENTS.md#L29) enforces *"Keep the skill lean (anti-rot)"* — put detailed lessons in `playbook/`, `catalog/`, `field-notes/`, and keep `.agents/skills/qol-mod-engineering/` short pointers. | We have ~12 high-value learnings (Unity 6 `HideManagerGameObject`, `TMP_Dropdown` hidden `Toggle`, `InventoryBlock.Start()` frame-1 wipe, UI allowlist, sidecar locks, `Stopwatch` telemetry, save-clone safety, `oss-audit` publish trigger, quality hierarchy, asymmetric pull). | **Keep `SKILL.md` untouched in length;** add `field-notes/planet-crafter-try1.md` + `catalog/reference-implementations.md`, update `catalog/qol-catalog.md` & `playbook/engineering-playbook.md`, and add only 1-line checklist pointers to `references/{game-onboarding,architecture-checklist,verification-and-evidence}.md`. |
| **D6** | **Brand Casing & `[private]` Tag Flexibility** | Mixed casing (`qol-craft`, `QoL Craft`, `QoL-Craft`); [`catalog/qol-catalog.md:44`](https://github.com/kinggs/qol-craft/blob/27f6a8f7b1859576ae07e2787069653e80ce703e/catalog/qol-catalog.md#L44) specifies `[private]` with brackets only. | In live play, Kenny naturally named a locker bare `private` without brackets; matching both `[private]` and bare whole-word `private` (word-boundary regex, so `"Deprived"` never false-positives) fixed it cleanly. | **Standardize UI/display brand on `QoL-Craft`** (repo slug stays `qol-craft`), and update `STO-6` to accept both `[private]` and bare whole-word `private` (case-insensitive). |

*(Already ruled **Yes** by Kenny on 2026-12-09: maintain a curated `catalog/reference-implementations.md` in `qol-craft` with vanilla benchmarks, top community mods, and explicit license boundaries.)*

---

## 2. File-by-File Change Plan for `../qol-craft`

### A. New File: `catalog/reference-implementations.md` *(Approved by Kenny)*
Seed directly from [`docs/Research.md`](Research.md#L64-L78) and expand for cross-game use:
- **Vanilla UX Benchmarks:**
  - *Factorio* — Personal Logistics `(min, max)` thresholds, auto-trash above max, pull below min, logistics groups.
  - *Terraria* — `Alt+Click` item favoriting (usable, never quick-stacked/sorted/trashed) + Quick Stack to Nearby Chests + visual deposit trails.
  - *Grounded* — Hot Deposit (`N`), per-chest exclusion toggle, blueprint/bench radius pull.
  - *Core Keeper* — Strict-match quick stack (`Q`), fast deterministic sort (`R`).
  - *Satisfactory* — Zoop line drag-build + Blueprint Designer.
- **Top Community Mods (with Explicit License & Clean-Room Boundary):**
  - *Valheim* — [`Goldenrevolver/QuickStackStore`](https://github.com/Goldenrevolver/QuickStackStore) (**MIT**) — Unified Quick Stack + Restock + `Alt+Click` favoriting/slot locking.
  - *Valheim* — *AzuCraftyBoxes* (check exact license before linking) — Combined inventory + chest recipe counts, container exclusion.
  - *Oxygen Not Included* — [`rolfwessels/upgrade-planner`](https://github.com/rolfwessels/upgrade-planner) (**MIT**) — Pure-logic linked NUnit tests without game DLLs, evidence-to-claim honesty, HTML UI prototyping, repo-local skills.
  - *Minecraft* — [`blackd/Inventory-Profiles`](https://github.com/blackd/Inventory-Profiles) (**AGPL-3.0 — copyleft design study ONLY, never copy code into MIT repos**) — `Alt+Click`/`K` locked slots, per-slot auto-refill toggles, bypass modifier.
  - *The Planet Crafter* — [`akarnokd/ThePlanetCrafterMods`](https://github.com/akarnokd/ThePlanetCrafterMods) (**Apache-2.0**) — BepInEx 5 / Unity 6 ecosystem reference (`HideManagerGameObject = true`, storage & crafting ergonomics).
  - *Raft* — [`red-socket/raft-qol`](https://github.com/red-socket/raft-qol) / [`kinggs/raft-qol`](https://github.com/kinggs/raft-qol) (**GPL-3.0 — copyleft, no code copied into MIT repos**) — PlayFab opt-in `ModNet`, settle-window sync, echo-gated `HoldToFill`.
- **Mandatory header rule:** Clean-room behavioral inspiration only; check exact repo & file licenses before touching any external code; never copy GPL/AGPL/source-available code into MIT repos.

### B. New File: `field-notes/planet-crafter-try1.md`
Mirror the structure of `field-notes/raft-qol.md`, recording:
1. **Metadata & Evidence Boundary:** Repo `kinggs/qol-craft-planet-crafter-try1-gemini` (MIT, commits `1a649bf` → `a5aa85c`), game `v2.104` → `v2.206` (Unity `6000.3.2` → `6000.3.27`, Mono `netstandard2.1`, BepInEx `5.4.23.6` `win_x64`, Arch/Omarchy + Proton Experimental). **Explicit boundary:** 32/32 pure-logic tests + solo host live verification complete; lock badge fix (`a5aa85c`), food quality live check, save/reload check, and multi-machine co-op matrix pending.
2. **Commit Ledger (`1a649bf` → `a5aa85c`):** All 9 commits and the technical pattern each proved.
3. **What Worked Really Well:**
   - Single-authority server inventory model (`InventoriesHandler._allWorldInventories` owns both backpacks & lockers) → zero split-ownership rollback complexity, native `_clientInventoryWatchers` busy detection, batched `DirtyInventory(..., ignoreEditingClient: true)`.
   - Pure-logic linked NUnit suite (`32` tests in `35 ms`, zero game DLLs) made rapid iteration on bidirectional logistics, quality hierarchy, `ItemLockSet`, and `ProtocolCodec` v2 effortless.
   - Sub-millisecond live performance (`0.14–0.69 ms` warm at `20m` across `207` constructed objects) via struct-only distance pre-cull, cached prefab classification (`Group.stableHashCode`), cached reflection fields + typed open delegate (`Delegate.CreateDelegate`), and skipping empty containers / non-consumable producer snapshots.
   - Data-driven quality hierarchy via `GroupItem.GetGroupValue()` (zero hardcoded item tier tables).
   - Native **Options → QoL-Craft** tab with live `STATUS` header (`BuildMetadata` + `CoopSession` sync state) cloned from vanilla UI controls.
4. **What Bit Us (Concrete Traps for Future Runs):**
   - **Unity 6 + BepInEx 5 black-screen hang:** `HideManagerGameObject = true` in `BepInEx.cfg` is mandatory; headless `-batchmode -nographics` booted cleanly while GUI hung permanently on `BootScene` → `Intro` (even blocking Hyprland `SUPER+W`). Automate setting it in install scripts!
   - **Unity `TMP_Dropdown` hidden `Toggle` trap:** Scanning `OptionsPanel.tabsContent` with `GetComponentInChildren<Toggle>()` matched the Language dropdown's internal template toggle, turning every mod checkbox into `"English"`. Always reject `TMP_Dropdown`/`Dropdown` ancestors and prefer native option-binder rows; strip `UiSliderFloat` helpers and update both title & value `TMP_Text`s on cloned sliders.
   - **Unity `SetDisplay()`-before-`SetActive(true)` lifecycle trap:** `InventoryDisplayer.SetInventoryBlocks` calls `SetDisplay()` on an inactive cloned slot, then calls `SetActive(true)`. Unity fires `InventoryBlock.Start()` a second time on frame 1, wiping `lockedImage.SetActive(false)`. Render custom slot overlays as dedicated non-raycast-blocking child GameObjects synced from **both** `SetDisplay` and `Start`.
   - **Blanket UI blocking frustrated real play:** Blocking `G` whenever any UI was open prevented quick-depositing while inspecting your backpack (`Tab`) or a locker. Switching to an explicit UI allowlist (`World`, `Equipment`, `Container`) + focused `TMP_InputField` guard felt vastly better and stayed safe in Chat & locker renaming.
   - **Seed/input machine hazard during asymmetric pull:** `MachineGrowerBase` / `MachineGrowerVegetationHarvestable` stores the **seed** in its primary inventory (`_inventory`) and growing world plants in `_secondInventory` (needing `CreateNewGrowable()` on harvest). Never pull blindly from all `Machine*` components; classify explicitly into `Excluded` / `CommunalStorage` / `ProducerOutput`.
   - **Progression-optional target stock default trap:** Defaulting `TargetPurifyStock = 1` on a non-toxic planet would spam `low stock: Purify x1` on every `G` press. Default optional/late-game categories to `0`.
   - **Save-clone display name trap:** Copying `Standard-1.json` → `QolTest-1.json` leaves two identical `"Standard-1"` entries in Load Game unless `"saveDisplayName"` inside the JSON is also updated.
   - **Public-repo OSS audit miss:** Switching from local-only work to a public GitHub push skipped `open-source-repo` / `oss-audit`; add an explicit pre-publish gate before `gh repo create` / first push.

### C. Updates to `catalog/qol-catalog.md` *(Subject to Rulings D1, D2, D3, D6)*
- Update `STO-4` acceptance checks (reach/LOS matched to vanilla base-automation scale per D2; explicit UI allowlist allowing Inventory/Container windows while blocking Chat/TextInput/Pause/Options).
- Update `STO-5` (Bidirectional Target-Stock Restock, Phase 1 deposit frees slots for Phase 2 restock, data-driven quality/tier hierarchy, progression-optional categories default to `0` per D1).
- Document **Asymmetric Container Roles** (`CommunalStorage` vs. `ProducerOutput` Pull-Only, drain producers before equal-quality lockers, exclude seed/input machines per D3).
- Update `STO-6` to accept both `[private]` and bare whole-word `private` (case-insensitive word boundaries per D6).
- Expand `INV-2` (`Alt+Click` lock): in dynamic list inventories without fixed slot indices, lock by persistent object ID in a **per-save** local mod sidecar outside game saves (zero save edits), **flushed on the game's Save hook** (never immediately on click, so quit-without-saving rolls back locks in sync with the save!). Keep item icons full brightness & usable, count locked consumables toward stock targets, transmit locked IDs in co-op RPCs, and document clearly that **instance locks** end on consume/chest-move while **type/category target-stock rules (`STO-5`)** survive consumption.
- Link `catalog/reference-implementations.md`.

### D. Updates to `playbook/engineering-playbook.md`
- **Two-speed verification gates (`Makefile`):** Document `make verify-and-fix` (fast format + pure-logic tests after every edit) vs. `make verify` (full format check + tests + `Release -warnaserror` + POSIX zip hygiene before done/PR), using `set -euo pipefail` in recipes.
- **Performance & hot-path discipline:** Struct-only distance pre-cull before touching Unity `GameObject`/`Collider`, prefab classification caching by stable group hash, typed open delegates (`Delegate.CreateDelegate`) over repeated `MethodInfo.Invoke`, cached hotkey parsing on `SettingChanged`, and opt-in `DebugLogging` + `Stopwatch` telemetry.
- **Unity 6 / UI cloning / Proton traps:** Add concise callout box for `HideManagerGameObject = true`, `TMP_Dropdown` hidden `Toggle`, `SetDisplay()`-before-`SetActive(true)` frame-1 `Start()`, and cloning a dedicated test save before live testing.
- **In-game Settings tab + live build/sync header:** Explicitly link the `raft-qol` (`fa9f1c1`) + Planet Crafter pattern (auto-stamped `b<count>.<sha>`, live `STATUS` header, real cloned Toggle/Slider controls, `ScrollRect` for >8 controls) so every greenfield mod gets it from Milestone 1!
- **Pre-publish OSS gate:** When transitioning a local `qol-craft-<game>` repo to public GitHub, run secret/path scan (`gitleaks` / `git log -p`) + repo hygiene audit (`LICENSE`, `SECURITY.md`, `.gitattributes`, `AGENTS.md` profile) before pushing.

### E. Updates to `architecture/multiplayer-patterns.md`
- Add **The Planet Crafter** (`Unity.Netcode.Runtime`, NGO `CustomMessagingManager`, single server authority over both backpacks & lockers, `_clientInventoryWatchers`, batched `DirtyInventory`) as Ecosystem #8 in Section 1's comparison table!
- Note under Section 3 (#5 Validate & Clamp): client-local preferences that affect server-side planning (`Alt+Click` locked `WorldObjectId`s, per-category target stocks, `RestockEnabled`, `PullFromProducers`) must be carried in the versioned, backward-safe `QuickDepositReq` payload (capped with explicit max array sizes like `MaxLockedIdEntries = 256`).

### F. Minimal Pointer Updates to `.agents/skills/qol-mod-engineering/references/` *(Per Ruling D5 — Anti-Rot)*
- `game-onboarding.md`:
  - Link `catalog/reference-implementations.md` during Step 1.2 (Audit vanilla QoL & existing mods).
  - Add Unity 6 + BepInEx 5 `HideManagerGameObject = true` check and test-save backup/clone step before first live test.
  - Mention including a live build/sync status header (and in-game Options tab if feasible) from Milestone 1.
- `architecture-checklist.md`:
  - Add 1-line check for **Asymmetric container roles** (`Excluded` / `CommunalStorage` / `ProducerOutput`) and **syncing client-local locks/stock targets** in guest RPCs.
- `verification-and-evidence.md`:
  - Add 1-line epistemic note: headless `-batchmode -nographics` boot proves plugin load & Harmony attach, **not** GUI scene transitions (`BootScene` → `Intro`), UI template cloning, or Unity frame-1 `Start()` lifecycle!

### G. Updates to `CREDITS.md` and `README.md`
- `CREDITS.md`: Add *Inventory Profiles Next* (`blackd/Inventory-Profiles`, AGPL-3.0, design study only) and *The Planet Crafter Mods* (`akarnokd/ThePlanetCrafterMods`, Apache-2.0, ecosystem awareness only) + clarify *QuickStackStore* (`Goldenrevolver/QuickStackStore`, MIT).
- `README.md`: Add `catalog/reference-implementations.md`, `playbook/live-testing-guide.md`, and `field-notes/planet-crafter-try1.md` to the Repository Map, and update Stage 0 → Stage 1 status per Ruling D4.

### H. New File: `playbook/live-testing-guide.md` *(Requested by Kenny, 2026-12-11)*
Reusable, versioned **Manual Playtest & Multi-Agent Evaluation Protocol** (linked from `README.md`, `AGENTS.md`, `playbook/engineering-playbook.md`, and `.agents/skills/qol-mod-engineering/references/verification-and-evidence.md` so the skill stays lean). Covers:
1. **Step 0 — Pre-Flight & Save Safety:** Back up main save offline, clone a dedicated test save (updating internal display name e.g. `"saveDisplayName"`), verify loader config (e.g., `HideManagerGameObject = true` on Unity 6 + BepInEx 5), and ensure `BepInEx/plugins/` contains only the single build under test (clean uninstall commands between builds).
2. **Stage A — Boot, Native Options UI & Telemetry Smoke (1–2 min):** Verify exact build stamp (`<semver>+b<N>.<sha>`) and zero Harmony errors in `LogOutput.log`; open native **Options → QoL-Craft** tab and confirm real checkboxes (no cloned dropdowns), live slider value readouts, smooth scrolling, live `STATUS` header, and setting persistence.
3. **Stage B — Solo Functional & Edge-Case Script (5–10 min):**
   - Trigger hotkey in-world AND with Inventory / Container UI open; confirm blocked in Chat, locker rename (`TextInput`), Pause, and Options.
   - Partial-fit saturation toast (`Deposited X ... (full: Iron x3)`).
   - Private locker exclusion with both `[private]` AND bare whole-word `private` (excluded from both push and pull).
   - Base-scale reach around corners + `DebugLogging = true` warm timing check (`< 2 ms` target).
   - Asymmetric Producer Pull: pull consumable from output-only machine (Water Collector / Auto-Crafter / Purifier); verify extra items are **never** pushed back into producers and seed/input machines are untouched.
   - Quality / Tier Hierarchy: empty food/consumables near mixed-tier storage → pulls highest quality first; holding extras above target → keeps best, deposits lower tier first.
   - `Alt+Click` Item Lock (`INV-2`): verify clear visual badge (survives frame-1 render), locked item stays on deposit while unlocked sibling deposits, unlock deposits cleanly, locked consumable counts toward stock target, **save + reload preserves lock**, and **quit *without* saving rolls back lock** (sidecar save-sync check!).
   - Shortfall & capacity edge cases: out-of-range low-stock toast (`low stock: Oxygen x1`) and Phase 1 freeing slots for Phase 2 restock on a full backpack.
4. **Stage C — Vanilla Save Safety Check:** Uninstall mod (or `DOORSTOP_DISABLE=1`), load the test save in vanilla → zero errors, exact item counts preserved.
5. **Stage D — Live Co-op Matrix:** Modded Host + Modded Guest, Modded Host + Vanilla Guest, Vanilla Host + Modded Guest, busy-locker skip, close/reopen, and 3-player last-slot contention race + disconnect/reconnect recovery.
6. **Stage E — Multi-Agent Parallel Evaluation Protocol:** Run agents in isolated sibling repos (`qol-craft-<game>-tryN-<agent>`), instruct them to build/verify/package `dist/*.zip` **without** installing into the shared game folder or launching the game, then install and score each zip one at a time against the exact same cloned test save and Stages A–C.

---

## 3. Attempt #1 Commit & Verification Evidence Ledger (`try1-gemini`)

| Commit | Summary | Verification Level |
|---|---|---|
| `1a649bf` | Milestone 1 Quick Deposit (`STO-4` + `STO-6`), pure-logic NUnit suite, NGO co-op protocol, `Makefile` & packaging scripts | Pure-logic tests + Release build + solo live test |
| `c202d17` | Allow Quick Deposit in Inventory/Container UI (`InputGuard` allowlist) + automate `HideManagerGameObject = true` | Pure-logic tests + live solo (`v2.104` / `v2.206`) |
| `a183bdd` | Mark repo clearly as Attempt #1 experimental run (Gemini) | Docs |
| `fc9eb83` | Default `RequireLineOfSight = false` + record live solo playtest findings | Pure-logic tests + live solo (`v2.206`) |
| `3c4cdfe` | Document Run 1 decisions & learnings in README | Docs |
| `dc6bbf0` | Hot-path perf optimization (struct pre-cull, prefab cache, open delegate, hotkey cache, `Stopwatch` telemetry) + native Options tab with `STATUS` header | Pure-logic tests + live solo (`0.14–0.19 ms`) |
| `9443248` | Fix `TMP_Dropdown` hidden-`Toggle` & slider value label bugs in Options tab; match bare `private` locker labels | Pure-logic tests + live solo screenshot (`v2.206`) |
| `285c5b2` | Bidirectional Target-Stock Restock, Asymmetric Producer Pull (`MachineGenerator`/`MachineAutoCrafter`), Quality Hierarchy (`GetGroupValue()`), `Alt+Click` lock sidecar, `20m`/`100m` reach, Protocol v2 | 32/32 pure-logic tests + live solo (`0.14–0.69 ms`, Water Collector pull & Iron lock verified) |
| `a5aa85c` | Fix missing lock indicator via dedicated `QolCraftLockOverlay` (gold border + top-left padlock) surviving frame-1 `InventoryBlock.Start()` | 32/32 pure-logic tests + Release build + **live solo verified** (`0.1.0+b9.a5aa85c`: gold badge, reload persistence, food quality hierarchy pulling Beans; surfaced sidecar save-sync quirk) |

---

## 4. Build Efficiency & `qol-craft` Ergonomics Retrospective (Attempt #1)

Honest review of how fast Attempt #1 went, where `qol-craft` helped vs. created friction, and what concrete upgrades to `qol-craft` will make Attempt #2 dramatically smoother and faster.

### What Accelerated Us (Keep & Amplify)
1. **Pure-logic linked NUnit suite (`35 ms` feedback loop):** Keeping `Logic/` engine-free with `make verify-and-fix` (~2s) + `make verify` (~3s) let us evolve Milestone 1 Quick Deposit → Bidirectional Restock + Quality Hierarchy + `Alt+Click` Lock + Protocol v2 with **zero regressions and sub-second iteration**.
2. **Direct assembly inspection upfront (`ICSharpCode.Decompiler` in `/tmp`):** Immediately resolved the authority model (host owns both backpacks and lockers), native busy-locker tracking (`_clientInventoryWatchers`), batched replication (`DirtyInventory`), machine output vs. seed hazards (`MachineGrowerVegetationHarvestable`), `GroupItem.GetGroupValue()`, and `InventoryBlock` UI internals.
3. **Clear `qol-craft` authority & verification guardrails:** Zero time wasted debating Tier 1/Tier 2 boundaries, opt-in `Hello`/`HelloAck` vanilla-peer safety, or honest claim classification.

### What Slowed Us Down & Caused Rework (5 of 9 Commits Were Preventable Rework)

| Friction / Rework Loop | Root Cause in `qol-craft` / Process | Concrete Fix to Fold Into `qol-craft` |
|---|---|---|
| **1. High kickoff context tax (8+ files across 5 dirs)** | Required reading `README`, `AGENTS`, `SKILL`, 3 `references/`, `catalog/`, `architecture/`, `playbook/`, and `field-notes/raft-qol.md`. Because `raft-qol`'s build-stamp + Options `STATUS` header convention was buried in prose, Pass 1 (`1a649bf`) missed it and required a retrofit (`dc6bbf0`). | Add a concise **"Day-1 Milestone 1 Non-Negotiables" checklist** in `references/game-onboarding.md` (8 checkboxes: build stamp `b<N>.<sha>`, live `STATUS` header + native Options tab, `DebugLogging` + `Stopwatch` telemetry, two-speed `Makefile`, test-save clone, loader quirk check, UI allowlist, `catalog/reference-implementations.md`). |
| **2. Unity 6 black-screen hang + UI allowlist (`c202d17`)** | `qol-craft` had no Unity 6 + BepInEx 5 `HideManagerGameObject = true` warning (headless `-batchmode` passed while GUI hung!), and no explicit UI allowlist guidance (we guessed blanket-blocking all UIs). | Document `HideManagerGameObject = true` (and automate it in install scripts) + headless-vs-GUI evidence limit + Inventory/Container UI allowlist with `TMP_InputField` guard. |
| **3. Strict LOS & `10m` reach rework (`fc9eb83`, `285c5b2`)** | `catalog/qol-catalog.md:48` prescribed *"wall interaction"*, conflicting with Planet Crafter's vanilla `20m` sphere `MachineAutoCrafter`. Also, bumping a BepInEx config default in code does **not** update an existing `.cfg` file during iterative testing! | Match default reach & LOS to the game's vanilla base-automation scale (D2), and remind agents in `playbook/engineering-playbook.md` to check/update existing live `.cfg` values when changing defaults during testing. |
| **4. Unity UI cloning & frame-1 lifecycle traps (`9443248`, `a5aa85c`)** | No playbook guidance for Unity UI pitfalls: (a) `TMP_Dropdown` embeds a hidden `Toggle` (cloned checkboxes became `"English"`), (b) slider rows carry dual `TMP_Text`s + `UiSliderFloat`, (c) `SetDisplay()` called before `SetActive(true)` causes frame-1 `Start()` to wipe `lockedImage`. | Add a compact **"Unity UI Patching & Cloning Pitfalls"** callout in `playbook/engineering-playbook.md`. |
| **5. Ad-hoc assembly inspection & late save protection** | Built a scratch `Inspect.csproj` from scratch to decompile DLLs; didn't back up/clone Kenny's save until mid-session (and hit duplicate `"saveDisplayName"` in Load Game on first clone). | Add a 10-line **"Fast Assembly Inspection Recipe"** (plus the 6 class families to inspect first: Inventory, Player/Input, UI/Options, Network/RPC, Machines/Producers, Save) and make **save backup + clone (updating internal display name)** Step 0 before first live launch. |
| **6. Missed pre-publish OSS hygiene gate** | `game-onboarding.md` says *"publish when the user asks"* without a pre-publish checklist, so pushing publicly skipped `open-source-repo` / `oss-audit`. | Add an explicit **Pre-Publish Gate** (`gitleaks` / `git log -p` secret & path scan + `oss-audit` / `SECURITY.md` / `.gitattributes` / `LICENSE`) to `playbook/engineering-playbook.md` & `references/game-onboarding.md`. |

### Expected Impact on Attempt #2
Folding Sections 1, 2, and 4 into `qol-craft` eliminates **all 5 rework loops** encountered in Attempt #1 — turning a 9-commit, multi-day build-and-fix cycle into a clean, 2-to-3-commit first playable delivery with native Options tab, build/sync status, `Stopwatch` telemetry, safe test-save cloning, and bidirectional logistics from day one.
