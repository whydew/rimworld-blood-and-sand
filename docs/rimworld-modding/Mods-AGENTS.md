# RimWorld Mods

<!--
Copy this file to C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods\AGENTS.md and replace the <...> paths with yours.
It's the machine-neutral version of Steven's Mods\AGENTS.md. MadeInAbyss's AGENTS.md says "read ../AGENTS.md first", and this is that file.
-->

**Target game version: 1.7** (Steam `unstable` beta branch, Waylith engine). `rw_doctor` is the truth for what's installed. Build and test against that.

Mods and frameworks lag behind game updates. When something breaks because a mod, framework, or tool targets an older version, figure it out yourself. Check the real game with `decompiler` and `rimworldforge`, then adapt, patch, or work around it. Explain what changed. Asking is the last resort.

This folder is the RimWorld `Mods` folder. Every subfolder is a mod RimWorld loads. Our mod projects live here next to the frameworks they build on. The tools live outside, in the toolbox.

## What makes this setup work

### 1. Check against the real game

Get Def fields from `rimworldforge`, C# behavior from `decompiler`, and in-game results from `gabs`. Memory and old forum posts come from older game versions.

### 2. Only mods in `Mods`

RimWorld loads every folder here as a mod (`Verse.ModMetaData.Init`). A tool folder, backup, or harness folder (`.codex/`, `.cursor/`, `.agents/`, `.muse/`) shows up as a broken mod. Plain files like this one are fine. Harness folders *inside* a mod folder (the kit) are fine too.

### 3. Local copies win

Harmony, HugsLib and VEF are also Workshop subscriptions. RimWorld loads the copy in this folder over a Workshop copy with the same packageId. That means edits and updates here are what the game runs.

## A small glossary

- **core files** means the MCP servers and frameworks listed below.
- **core mods** means the mods we always play with, listed below.
- **toolbox** means `C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox` (your clone of `Steve524/RimWorldModToolbox`).
- **mod project** means one of our own mods in a subfolder here, such as `MadeInAbyss`. Start a new one with `python C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\kit.py --new <ModFolder>`, open that folder, and run `/rimworld-team`.

## Core mods

We play with these in every game. Every new and existing mod project must work alongside them.

| Mod | Folder | packageId | Source |
|---|---|---|---|
| Allow Tool | `AllowTool` | `UnlimitedHugs.AllowTool` | Fork `whydew/AllowTool`. Needs HugsLib. |
| RimHUD | `RimHUD` | `Jaxe.RimHUD` | Fork `whydew/RimHUD` |
| Smarter Construction | `SmarterConstruction` | `dhultgren.smarterconstruction` | Fork `whydew/SmarterConstruction` |
| Multiplayer | `Multiplayer` | `rwmt.Multiplayer` | Fork `Steve524/Multiplayer` of `rwmt/Multiplayer`. Needs Prepatcher (`zetrith.prepatcher`, Workshop). |

On a conflict, fix the mod project first. Change a core mod only when asked, or when a change there is genuinely required to make the other mod work. In that case, say what you changed and why.

Multiplayer needs deterministic simulation. Game-state changes in a mod project go through Multiplayer's sync API (`[SyncMethod]`, `MP.RegisterSync*`), and randomness uses the game's `Rand`, never `System.Random`.

## Paths

| Path | Use |
|---|---|
| `C:\Program Files (x86)\Steam\steamapps\common\RimWorld\` (game files; in 1.7 the DLLs are in the game root) | **Read-only.** Decompile and inspect for vanilla behavior and API signatures. C# projects reference the DLLs here. |
| `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\` | **Read-only.** `Player.log` / `Player-prev.log` for crashes and Harmony errors, plus `Config\` (including `ModsConfig.xml`, the live mod list) and `Saves\`. Write here only when asked. |

## MCP servers

Installed in `C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\mcp`. They are project-only, never global. Each mod project gets them, plus the `rimworld-team` and `rimworld-forge` skills, from the toolbox kit: `python C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\kit.py <ModFolder>`. Open a mod folder as the project to use them.

| Server | Use it to |
|---|---|
| `rimworldforge` | Search and inspect real vanilla, DLC and installed-mod Defs before writing XML, then generate, validate and build mods and analyze `Player.log`. Follow the `rimworld-forge` skill. |
| `decompiler` | Read the game's C# code. Load it with `gameDir` = `C:\Program Files (x86)\Steam\steamapps\common\RimWorld`. Use it to find Harmony patch targets and to see how vanilla really behaves. |
| `gabs` | Launch RimWorld (`games_start rimworld`) and drive the live game through RimBridgeServer: state, debug actions, screenshots, mod settings. Config: `~/.gabs/config.json`. |

## Frameworks

**Default: no framework.** Prefer vanilla (XML, `PatchOperation`s, `ModSettings`, your own C#). Add a framework only for a named feature you actually use. Each one is a dependency players must install, and its `About.xml` must list the target game version.

| Mod | packageId | Use when | Skip when | Source |
|---|---|---|---|---|
| Harmony | `brrainz.harmony` | Patching existing vanilla or other-mod methods (prefix, postfix, transpiler). Game-state changes still go through MP sync. | XML-only, or your own new classes (comps, jobs, defs) do the job | Release zip, `pardeike/HarmonyRimWorld`. Load first. |
| HugsLib | `UnlimitedHugs.HugsLib` | Rarely: a HugsLib-only feature like update news | Vanilla `ModSettings`, `GameComponent` or `MapComponent` covers it. Allow Tool needing it is not a reason. | Release zip, `UnlimitedHugs/RimworldHugsLib`. Needs Harmony. |
| XmlExtensions | `imranfish.xmlextensions` | An XML-only mod needs a settings menu, or patch ops vanilla can't express | You ship C# anyway, or vanilla patch ops are enough | Release zip, `15adhami/XmlExtensions`. Needs Harmony. |
| Vanilla Expanded Framework (folder `VanillaExpandedFramework`) | `OskarPotocki.VanillaFactionsExpanded.Core` | Reusing a named VEF system (PipeSystem, MVCF abilities/verbs, KCSG, Outposts, its comps). Read its `Source` first. | A small feature you can write yourself. It's a heavy install. | Git clone, `Vanilla-Expanded/VanillaExpandedFramework` (built DLLs committed). Needs Harmony. |
| RimBridgeServer | `brrainz.rimbridgeserver` | Dev only: the in-game half of `gabs`. Keep it enabled. | Always skip in a mod's `About.xml` | Release zip, `Steve524/RimBridgeServer` |

When a mod project uses a framework (never RimBridgeServer), add it to `modDependencies` and `loadAfter` in that project's `About.xml`. If you also patch directly, declare Harmony yourself.

## "Update core files"

When asked to **update core files**, update everything in the two tables above:

1. For each release-zip mod and tool, compare the installed version with the latest GitHub release (`gh release view -R <repo>`). Skip any that are current.
2. Download each new release into its own temp folder, check the `.sha256` when one ships, and replace the old folder. The new folder needs `About/About.xml` at its root.
3. VEF: `git -C VanillaExpandedFramework pull --ff-only`.
4. RimWorldForge: `git -C C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\mcp\RimWorldForge pull`, then `C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\mcp\RimWorldForge\.venv\Scripts\python -m pip install -e C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\mcp\RimWorldForge`.
5. DecompilerServer (`Steve524/DecompilerServer`, win-x64 zip) and GABS (`Steve524/GABS`, windows-amd64 zip): replace the folders in `C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\mcp`.
6. Done when every item is on its latest release or commit. Check that each mod has a valid `About.xml` that lists the game version above, and that each MCP server starts and lists its tools.
7. Report a table of old version → new version, plus anything that no longer lists the current game version.

Close RimWorld first. A running game locks the DLLs.

## The two ways to hurt yourself

1. **Writing to read-only paths.** The game folder and the player-data folder in Paths hold your real install, mod list and saves.
2. **Deleting instead of moving.** Move old versions of a mod or tool to `C:\Users\15bla\.t3\projects\rimworld-mods\RimWorldModToolbox\backups`, never delete them. Keep backups outside `Mods`, or they load as duplicate mods.
