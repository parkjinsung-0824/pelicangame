# Low Poly Gun Pack

15 low poly guns for Unity, plus a rifle round and a pistol round. By Living Skies Interactive.

The same guide is in `Documentation.pdf` beside this file.

## Quick start

1. Import the package into a URP project (Unity 6000.0 or newer).
2. Open `Scenes/Gallery` or `Scenes/Viewer` and press Play.
3. Drag a gun from `Prefabs` into your scene. The other colorways are in `Prefabs/Colorways`.

No code is needed. The scripts only run the demo scenes.

## What's inside

| Folder | Contents |
|---|---|
| `Models` | One FBX per gun; `Models/Ammo`: the two rounds |
| `Prefabs` | One prefab per gun, with attachment points and a Box Collider |
| `Prefabs/Colorways` | Each gun in two more colorways |
| `Prefabs/Ammo` | The two rounds, plus their bullets and casings on their own |
| `Materials`, `Textures` | One material per colorway, on a 64x64 palette texture |
| `Icons` | A side-view sprite of each gun |
| `Scenes`, `Scripts` and the `Demo` folders | The demo scenes and what they use |

## How the guns are set up

- 1 unit = 1 meter. The barrel points along +Z, the top is +Y and the right side is +X. No object is rotated or
  scaled.
- The pivot is the grip, so a gun parented to a hand bone sits where it's held.
- Each gun has a `Body` and its moving parts (`Magazine`, `Slide`, `Hammer`, `ChargingHandle`, `Bolt`, `Pump`) as
  separate objects, plus optional pieces you can switch off (`Scope`, `Foregrip`, `Bipod`). Move a part by changing
  its local position.
- Each prefab has a Box Collider. Remove it if a character holds the gun.

## Attachment points

Empty objects on each prefab, each pointing the way it's used:

| Point | Where |
|---|---|
| `Muzzle` | The end of the barrel |
| `Ejection` | Where spent cases come out, pointing the way they fly |
| `SightRear`, `SightFront` | The tops of the iron sights |
| `Scope/SightRear`, `Scope/SightFront`, `Scope/Eyepoint` | The scope's two ends, and the eye behind it |
| `RailMount`, `UnderMount`, `MuzzleMount` | Where a sight, a grip or a suppressor would go |

## Ammo

`RifleRound` and `PistolRound`, each made of a `Casing` and a `Bullet`. The casings and bullets also have prefabs of
their own.

## Demo scenes

- **Gallery:** every gun turning on its own stand.
- **Viewer:** one gun at a time. Use the buttons on screen, or the keys: Left/Right to change gun, Up/Down to change
  colorway, P to pull the parts apart and Space to pause. Drag to turn the gun and scroll to zoom.
- In both scenes, H hides the text and F12 saves a screenshot.

## Guns

| Prefab | Kind | Length (m) | Triangles | Moving parts | Optional pieces |
|---|---|---|---|---|---|
| ClassicPistol | Pistol | 0.22 | 498 | Hammer, Magazine, Slide | - |
| TacticalPistol | Pistol | 0.19 | 1,000 | Hammer, Magazine, Slide | - |
| MicroSMG | Submachine gun | 0.60 | 1,300 | ChargingHandle, Magazine | - |
| CompactSMG | Submachine gun | 0.70 | 1,346 | ChargingHandle, Magazine | - |
| ModernCarbine | Carbine | 0.86 | 1,728 | ChargingHandle, Magazine | Foregrip |
| ShortCarbine | Carbine | 0.78 | 1,757 | ChargingHandle, Magazine | - |
| AssaultRifle | Assault rifle | 0.94 | 3,252 | ChargingHandle, Magazine | - |
| ModularRifle | Battle rifle | 0.99 | 966 | ChargingHandle, Magazine | - |
| BattleRifle | Scoped battle rifle | 1.18 | 2,028 | ChargingHandle, Magazine | Scope |
| BullpupLMG | Bullpup light machine gun | 0.84 | 1,228 | ChargingHandle, Magazine | Bipod |
| PumpShotgun | Pump shotgun | 0.98 | 844 | Pump | - |
| CombatShotgun | Combat shotgun | 1.04 | 792 | Pump | - |
| BoltRifle | Bolt-action rifle | 1.10 | 1,052 | Bolt | Scope |
| MarksmanRifle | Marksman rifle | 1.14 | 1,296 | ChargingHandle, Magazine | Scope |
| SniperRifle | Sniper rifle | 1.11 | 1,158 | ChargingHandle, Magazine | Scope |


## Materials

The guns use URP Lit materials. Each colorway is a small palette texture: to recolor a gun, paint its swatches. For
the Built-in pipeline, switch the materials to Standard; for HDRP, to HDRP/Lit. Use the same textures.

## Support

https://livingskiesinteractive.com/support or support@livingskiesinteractive.com
