# RimWorld Multiplayer API (`rwmt/Multiplayer`) Reference

Verified against the local RimWorld 1.7 Multiplayer fork at `C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods\Multiplayer` (`About/About.xml`, `Source/Client/Multiplayer.csproj`, `1.7/Assemblies/0MultiplayerAPI.dll`, and `Source/Client/Syncing/`).

---

## 1. NuGet Package & Version for RimWorld 1.6 / 1.7

- **NuGet package:** [`RimWorld.MultiplayerAPI`](https://www.nuget.org/packages/RimWorld.MultiplayerAPI/) (source: [`rwmt/MultiplayerAPI`](https://github.com/rwmt/MultiplayerAPI))
- **Version:** **`0.6.0`** (`MP.API == "0.6"`).
- **Verification in 1.7:** `Multiplayer/Source/Client/Multiplayer.csproj` (targeting RimWorld 1.6 and 1.7) directly uses:
  ```xml
  <PackageReference Include="RimWorld.MultiplayerAPI" Version="0.6.0" />
  ```
  and outputs `0MultiplayerAPI.dll` (compiled for `.NETFramework,Version=v4.7.2`) into `1.7/Assemblies/0MultiplayerAPI.dll`, which runs under RimWorld 1.7's `.NET 10 CoreCLR` Waylith engine.

---

## 2. Referencing It So the Mod Still Runs When Multiplayer Is Absent

Decompiling `Multiplayer.API.MP` in `0MultiplayerAPI.dll` shows how it decouples from `Multiplayer`:
```csharp
static MP()
{
    Assembly assembly = LoadedModManager.RunningMods
        .SelectMany(m => m.assemblies.loadedAssemblies)
        .FirstOrDefault(a => a.GetName().Name == "Multiplayer");
    if (assembly == null) {
        Sync = new Dummy(); // enabled remains false
        return;
    }
    Sync = (IAPI)assembly.GetType("Multiplayer.Common.MultiplayerAPIBridge")
        .GetField("Instance").GetValue(null);
    enabled = true;
}
```

### How to reference it in `BloodAndSand.csproj`
- **Do NOT put `ExcludeAssets="runtime"` on `RimWorld.MultiplayerAPI`** if you place `[SyncMethod]` attributes directly on `ArenaActions`!
  - Why: When the Multiplayer mod is **not** installed, `ExcludeAssets="runtime"` omits `0MultiplayerAPI.dll` from your mod's `Assemblies/` folder. At runtime, RimWorld's `ModAssemblyHandler.AssemblyIsUsable` (`asm.GetTypes()`) or JIT/attribute reflection on `[SyncMethod]` will throw `FileNotFoundException` / `ReflectionTypeLoadException` for `0MultiplayerAPI`.
  - When `0MultiplayerAPI.dll` **is** shipped in `Assemblies/` (default `<PackageReference Include="RimWorld.MultiplayerAPI" Version="0.6.0" />`), `MP` safely initializes `Sync = new Dummy()` (`MP.enabled == false`) when `Multiplayer` is absent, and `[SyncMethod]` attributes sit passively as metadata.
  - Note: Multiple mods bundling `0MultiplayerAPI.dll` is the standard pattern for `RimWorld.MultiplayerAPI` (`ModAssemblyHandler.ReloadAll` calls `Assembly.LoadFrom` on each `.dll` in `Assemblies/`). Keep `0MultiplayerAPI.dll` on the exact `0.6.0` NuGet version matching `Multiplayer`. (Alternatively, if you don't want to bundle `0MultiplayerAPI.dll`, you must omit `[SyncMethod]` attributes and isolate all `MP.*` calls in a separate helper class only loaded/called inside `if (ModsConfig.IsActive("rwmt.Multiplayer"))` — bundling `0MultiplayerAPI.dll` `0.6.0` is much simpler and matches `plan.md`'s `[SyncMethod]` design).
- **Initialization guard:**
  ```csharp
  [StaticConstructorOnStartup]
  public static class BloodAndSandModInit
  {
      static BloodAndSandModInit()
      {
          if (MP.enabled)
              MP.RegisterAll();
      }
  }
  ```
  `MP.RegisterAll()` inspects `Assembly.GetCallingAssembly()` (`StackTrace().GetFrame(1)`), calling `Sync.RegisterAllAttributes(assembly)` which discovers all `[SyncMethod]`, `[SyncWorker]`, `[SyncField]`, `[SyncDialogNodeTree]`, and `[PauseLock]` attributes in your assembly.
- **No `MP.Watch*` / `Dummy` trap:** Never call `MP.Register*` or `MP.Watch*` when `!MP.enabled` — `Dummy` throws `UninitializedAPI` on every registration/watch method! Reading `MP.enabled`, `MP.IsInMultiplayer`, `MP.InInterface`, `MP.IsHosting`, and `MP.IsExecutingSyncCommand` is always safe (`Dummy` returns `false`/`null`).

---

## 3. `[SyncMethod]`, `MP.RegisterSyncMethod` & `MP.RegisterSyncWorker` for `ArenaActions`

### Built-in Serialization for `Pawn` and `Settlement`
Verified in `Multiplayer/Source/Client/Syncing/Dict/SyncDictRimWorld.cs`:
- **`Pawn`** (via implicit `Thing` sync worker, lines 790–866): **Already supported out of the box** — both when spawned on a map (`thingIDNumber` + `Map`), inside a `WorldObject` like a `Caravan` (`ThingOwnerUtility`), or inside a `ThingComp`/`WorldObjectComp`. *Caveat:* A `Pawn` stored only in a custom mod tracker (not spawned, not in a `Caravan`, not in a `WorldObject`'s `ThingOwner`) will log `Thing ... is inaccessible` and deserialize as `null`!
- **`Settlement`** (via implicit `WorldObject` sync worker, lines 975–986): **Already supported out of the box** — serialized by `worldObj.ID` and looked up in `Find.World.worldObjects.AllWorldObjects` (and `Find.World.pocketMaps`).
- **`Caravan`**, **`Faction`**, **`Map`**, **`Def`** subclasses, **`List<T>`** of synced types, primitives (`int`, `string`, `bool`, `float`), and **`IntVec3`**: **All already supported out of the box.**

### Using `[SyncMethod]` on Static `ArenaActions`
Because `Pawn` and `Settlement` (and `Caravan`, `List<Pawn>`, `int`, `string`) are already handled, **no custom `SyncWorker` is needed for `Pawn` or `Settlement`**.

```csharp
public static class ArenaActions
{
    [SyncMethod(cancelIfAnyArgNull = true)]
    public static void StartBout(Caravan caravan, Settlement settlement, string boutId, List<Pawn> fighters)
    {
        // Deterministic simulation code only; uses Verse.Rand, never System.Random
    }

    [SyncMethod(cancelIfAnyArgNull = true)]
    public static void ResolveLoserFate(Pawn loser, Settlement hostSettlement, LoserFateChoice choice)
    {
        // Execute / release / enslave
    }
}
```
- **Alternative (imperative registration):** `MP.RegisterSyncMethod(typeof(ArenaActions), nameof(ArenaActions.StartBout)).CancelIfAnyArgNull();` inside `if (MP.enabled)`.
- **How `[SyncMethod]` works at runtime (`SyncMethod.cs`):**
  1. `Sync.RegisterAllAttributes` patches the method via `SyncUtil.PatchMethodForSync`.
  2. When called locally while `Multiplayer.ShouldSync` is true (`InInterface && !dontSync`, i.e. from UI outside ticking/command execution), `SyncMethod.DoSync` cancels original execution, serializes all arguments + `SyncContext`, and sends a network command (`ScheduledCommand.Global` if no `Map` context, or `map.uniqueID` if a `Map` argument/context is present).
  3. On the simulation tick on **all** clients, `SyncMethod.Handle` deserializes arguments and invokes the real method body deterministically (`ExecutingCmds == true`, `InInterface == false`).
- **Parameters & `SyncContext`:**
  - Use `SyncContext.None` (the default) for static `ArenaActions` methods that receive explicit `Settlement` / `Caravan` / `Pawn` arguments—do **not** set `SyncContext.MapSelected` or `WorldSelected` unless the method reads `Find.Selector` / `Find.WorldSelector`.
  - Use `cancelIfAnyArgNull = true` so if a pawn died or a world object disappeared before the network command arrived, the action safely no-ops instead of throwing NRE.
  - Note on `Map` context: `SyncMethod.DoSync` routes commands to `ScheduledCommand.Global` unless `context.map` is set (e.g. a `Spawned` `Thing` sets `context.map = thing.Map`). Because world-caravan/settlement actions are global, keeping `Pawn` spawned on one map or in a `Caravan` (`WorldObject`) routes cleanly (do not mix arguments spawned on two different maps in one call—that throws `map mismatch` in `SyncMethod.DoSync` lines 110–111).
- **When you WOULD need `MP.RegisterSyncWorker<T>`:**
  Only if an `ArenaActions` parameter is a custom mod class/struct (e.g. `BoutOffer` or `ArenaRecord`) that does not implement `ISyncSimple` or `IExposable` (with `[SyncMethod(exposeParameters = new[] { 2 })]`). For simple value objects, passing primitive IDs (`string boutDefName`, `int offerIndex`) or implementing `ISyncSimple` avoids needing a custom `SyncWorker` altogether.

---

## 4. Calling Synced Methods from Dialogs (`Window`)

Verified in `Multiplayer.cs`, `SyncMethod.cs`, `SyncUtil.cs`, and `PersistentDialogs.cs`:

1. **UI (`Window`) is local-only:** Each player's `Find.WindowStack` is local. Opening a `Window` (e.g. from a Caravan `Command_Action` gizmo) only opens it for the local player—do not mutate game state or consume `Rand` inside `Window` constructors or `DoWindowContents`.
2. **Button clicks call `ArenaActions.*` directly:**
   - Inside a button callback (`if (Widgets.ButtonText(...))`), call `ArenaActions.StartBout(...)` and close the dialog (`Close()`).
   - **Never mutate game state in the UI before or after the call:** In Multiplayer, calling `ArenaActions.StartBout(...)` returns immediately *without* executing the method body locally (it only queues a network command). Reading `arenaMap` or updated Elo immediately on the next line after calling a `[SyncMethod]` will see stale state in Multiplayer!
   - If the dialog stays open after an action (e.g. a multi-step choice), have `DoWindowContents` render directly from live game state (e.g. the `WorldComponent` or `PocketMapParent`), so it automatically updates on the tick the synced command executes.
   - If you want to prevent double-clicks during the network round-trip, disable the button locally until state changes (or check `MP.IsInMultiplayer`), rather than mutating state locally.
3. **Avoid `Dialog_NodeTree` unless using `PersistentDialog`:**
   - Multiplayer has special handling (`PersistentDialog` / `MP.RegisterSyncDialogNodeTree`) for vanilla `Dialog_NodeTree` (negotiation/quest dialogs) that turns every option click into a synced command across clients. For custom mod UI (`Window` subclasses like `Dialog_Arena`), calling static `[SyncMethod]` methods on `ArenaActions` from button handlers is the standard, much cleaner pattern.
4. **Determinism rules inside `ArenaActions` and simulation:**
   - All randomness must use `Verse.Rand`, never `System.Random`.
   - Never gate game-state writes on `Find.CurrentMap`, `CameraJumper`, or `Find.Selector` inside `[SyncMethod]` bodies. (UI camera jumps like `CameraJumper.TryJump` should run only for `MP.IsExecutingSyncCommandIssuedBySelf` or outside synced simulation if local-only).
