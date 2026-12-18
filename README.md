# VFX Reconfigured: source and build

A Kerbal Space Program 1.12.5 addon to **Volumetric Explosion FX** (VEFX) and **Volumetric Ground FX** (VGFX) by
Warnix. VEFX and VGFX draw the explosions and the engine ground effects; this addon draws its own effects over them
(exotic fuels, batteries, Far Future Weaponry's weapon looks, an effects API for other mods) and gives one settings
window for all three. See `LICENSE` and `CREDITS.md`.

Player documentation: `package/README.md` (shipped in the mod folder). Changes: `package/CHANGELOG.md`.

Up to 0.16 this repository merged VEFX and VGFX into one mod (their histories are still here, under the
`upstream/vefx/<tag>` and `upstream/vgfx/<tag>` tags and in the history before 1.0.0).

## Layout

| Path | What |
|---|---|
| `src/Core/` | Pure logic, no KSP or Unity: exotic fuels (`Exotic`), what is drawn for an event (`Extras`), part snapshots, settings |
| `src/Rendering/` | The effect pool (`ExtrasPool`), glows and lens (`ExoticFx`, `LensPass`), recolours, spark sound, the shader bundle (`AddonAssets`), the settings model |
| `src/Unity/` | Spark jets (`SparkJets`) |
| `src/Ksp/` | The flight controller (`AddonController`), VEFX's and VGFX's settings by reflection (`Upstream`), the settings window, BDArmory's explosions (`CombatBridge`) |
| `src/EffectsApi.cs` | The public effects API for other mods (lens, glow, tint sphere, glowing volume, looks, time zones) |
| `RenderAssets/` | The Unity project for the shader bundle (ExoticGlow, GravLens, TintSphere, Particle) |
| `Tests/` | Checks of `src/Core` (no game needed) |
| `tools/build.py` | Builds `build/VolumetricFXReconfigured.dll` |
| `tools/shaders.py` | Builds `build/shader-bundles/<target>/vfxr-<target>.unity3d` with Unity 2019.4.18f1 |
| `tools/package.py` | Assembles `build/GameData/VolumetricFXReconfigured`, zips it into `release/`, `--deploy` installs it |
| `tools/make.py` | Everything in order: shaders, plugin, tests, package (`--deploy`) |
| `tools/release.py` | Windows: builds against stock KSP and publishes the GitHub Release for the tagged version (asks first) |
| `package/` | Hand-written files shipped in the mod folder (README, CHANGELOG) |

## Build

The shader bundle can only be rebuilt on Windows (Unity 2019.4.18f1 can't be licensed on current Linux). On Windows:

1. Install Git, Python 3, the .NET SDK 8 or newer, and Unity Hub with Unity **2019.4.18f1** (Windows Build Support is
   included on Windows).
2. `git clone https://github.com/TheWaxed41/VFX-Reconfigured.git`
3. Copy `config.example.json` to `config.local.json` and set your KSP folder (`kspRoot`), a stock KSP 1.12.5 for
   releases (`releaseKspRoot`) and `Unity.exe`.
4. `py tools\make.py --deploy` builds everything and installs it into KSP (`--no-shaders` skips the Unity step).
   Install VEFX and VGFX in that KSP too.

`kspRoot` can be a KSP Retooled install (its newer Unity ships `netstandard.dll`, which the build then references), but
a DLL built against it doesn't load in stock KSP. So `release.py` builds against `releaseKspRoot`, refuses one that is
Retooled, and refuses a zip whose DLL references netstandard.

To publish a release (Windows, with the GitHub CLI logged in: `winget install GitHub.cli`, `gh auth login`): check out
the version's tag and run `py tools\release.py`. It checks the tag, builds, shows the notes and asks before publishing
(`--no-build`, `--no-shaders`, `--draft`).

Elsewhere, `python3 tools/build.py` compiles the plugin (only `kspRoot` needed: a folder with `KSP_x64_Data/Managed`)
and `dotnet run --project Tests/VFXReconfigured.Tests.csproj -c Release` runs the tests.

## How it works with VEFX and VGFX

- No reference to either at build time: `Ksp/Upstream.cs` finds them by assembly name and reads and writes their
  settings by reflection (VEFX: `SettingsStore.Settings`, `Touch`, `Save`, `Reset`, `FxSettings.Validate`, its test
  explosions; VGFX: `GeSettings.Renderer`, `PersistentMarks`, `NotifyChanged`). A setting a newer version renames only
  hides its row of the window.
- `AddonController` watches destroyed parts (`onPartWillDie`/`onPartDie`) and BDArmory's detonations (`CombatBridge`,
  watching only: VEFX hides and draws them itself) and starts the extras (`Extras.ForPart`, `Extras.ForLook`) in its own
  effect pool, which follows the explosion's gas as VEFX's does.
- Its shaders and their globals are named `VFXReconfigured/...` and `_Vfxr...`, its bundle `vfxr-<target>.unity3d`, so
  nothing clashes with VEFX's bundle. It only ever turns the cameras' depth texture on (VEFX shares the cameras).
