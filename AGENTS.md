# Blood & Sand: Arenas of the Rim (RimWorld mod)

A standalone RimWorld 1.7 mod: arenas, gladiator bouts, tournaments and rankings at faction settlements, later your own. It is **not part of Rimlike** and must not depend on it. The design is in [docs/design.md](docs/design.md).

Read [docs/rimworld-modding/Mods-AGENTS.md](docs/rimworld-modding/Mods-AGENTS.md) first: target version, core mods (including the Multiplayer sync rules), read-only paths, MCP servers and framework policy. It is a copy of the global `Mods\AGENTS.md`; the original wins when they differ.

## Game and build

- Target the local install: `C:\Program Files (x86)\Steam\steamapps\common\RimWorld`, 1.7.5005, Waylith engine (.NET 10 CoreCLR). `RimWorldWin64_Data\Managed` no longer exists; csprojs that reference it won't build.
- C# setup: `TargetFramework net10.0`, `ImplicitUsings disable`, `GenerateDependencyFile false`, `PackageReference Krafs.Rimworld.Ref 1.7.5005-unstable` with `ExcludeAssets="runtime"`.
- Harmony 1.7: `C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll`.
- Core game only is required. Royalty, Ideology, Biotech and Anomaly content loads only when that DLC is active (`MayRequire` in XML, `ModsConfig.*Active` checks in C#).

## Testing tools

Prove behavior in the running game. "It compiles" is not done.

| Tool | Use it for |
|---|---|
| **`ilspycmd`** (installed globally) | Reading vanilla C# before patching it: `ilspycmd -t RimWorld.Lord "<RimWorld>\Assembly-CSharp.dll"`. Check every type, member and signature you patch. |
| **Self-test harness** (copy Rimlike's pattern) | The main regression check: `Tools/selftest.ps1 -Mode <mode>` launches RimWorld with `-quicktest`, a `Source/SelfTest.cs` drives the scenario and writes `[BSTEST]` lines to `Player.log`. Reference: `Roguelike/Tools/selftest.ps1` and `Roguelike/Source/SelfTest.cs` on `main` of `whydew/rimlike`. Close RimWorld first. |
| **`Player.log`** | `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Player.log`. A run passes only with zero new red errors and every expected `[BSTEST]` line. |
| **RimWorld Mod Toolbox** MCP servers | `rimworldforge`, `decompiler`, `gabs`; see the Mods doc above. |
| **Dev mode debug actions** | Add a **Blood & Sand** debug-action category for anything a test needs by hand: start a bout, force a kidnapping event, set a ranking, end a round. |

## Rules

- Put scratch files and log dumps under `maintenance/<date>/<task>/` (git-ignored).
- Log progress briefly in the relevant `docs/*-log.md` as work proceeds.
- The repo is public: no secrets, saves or personal data in commits.
