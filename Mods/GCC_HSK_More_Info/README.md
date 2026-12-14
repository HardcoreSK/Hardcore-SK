# HSK More Info

A quality of life mod for Hardcore SK, RimWorld 1.7. It needs Core SK and Combat Extended.

It shows the information you need most often in the inspect pane:

- pawns: current move speed and suppression
- apparel: sharp and blunt armor
- fabric and leather: their effect on beds
- beds: immunity gain speed and rest effectiveness
- work tables: work speed
- ammo, guns and turrets: projectile stats

It also adds a suppression bar to the needs tab and product counts to recipe descriptions. Each kind of information can be turned off in the mod options.

![Example](https://user-images.githubusercontent.com/34233184/116244734-e24ffa00-a770-11eb-9bb3-719764c4b32c.png)

# RimHUD widgets

With [RimHUD](https://github.com/Jaxe-Dev/RimHUD) active, two more widgets can be placed in its layout editor:

- **suppression**: a bar with marks for the suppression threshold and for hunkering down
- **move speed**: current speed and way of moving

The quickest way to use them is the `HSK More Info` preset in the RimHUD settings: the `Dubs Bad Hygiene` layout with both widgets added. It shows the suppression bar for colonists only; to see it for enemies too, change the targets of its row and turn on enemy suppression in the mod options. After loading it, save it as a preset of your own. RimHUD 1.18 does not find presets of other mods again after a restart and goes back to its default layout.

# Debug tools

The `HSK Debug` group in the debug actions menu shows lords, the storyteller and its event queue, the sky and the comps of a thing.

![Preview2](https://user-images.githubusercontent.com/34233184/116262661-66aa7900-a781-11eb-995d-cffd2010069c.png)

# Source code

Build with `dotnet build Source/HSK-More-Info.csproj -c Release`. The DLL goes to `Assemblies`.

| Folder | Content |
|---|---|
| `Source/Settings` | The mod options. A new option is one `Toggle` in `MoreInfo_Settings` and two texts. |
| `Source/Inspect` | The inspect pane. Each kind of information is an `InspectSection`; `GetInspectString_Patches.cs` lists which class gets which sections. List a section for one class only: the patches also run for subclasses, so its text would appear twice. |
| `Source/Pawns` | Suppression and move speed, shared by the inspect pane, the needs tab and the RimHUD widgets. |
| `Source/RimHUD` | The widget classes. RimHUD calls them by reflection, so there is no reference to its DLL and the signature of `GetParameters` must not change. Their defs are in `RimHUD/Defs`, which loads only with RimHUD. |
| `Source/Recipes` | Product counts in recipe descriptions. |
| `Source/DebugTools` | The debug actions. |

`Source/libs/CombatExtended.dll` is a copy of the DLL in the Hardcore SK pack. Update it when the pack updates Combat Extended.
