# Fuel Burners

A single-player, third-person vehicular combat game in the spirit of World of Tanks, Tanki Online and War Thunder. You drive a wheeled tank through a campaign of maps, capture enemy flags, and manage fuel, ammo and module damage along the way.

Built as the final project for the **Unity II** course at KBTU.

> **Status:** in development, playable prototype. Built with Unity 6 (6000.3.8f1), HDRP, and the new Input System.

![Main menu](<img width="1920" height="1068" alt="FuelBurners Main Menu" src="https://github.com/user-attachments/assets/9fdd618d-087e-48bb-b82e-7781404835be" />)

---

## Gameplay

| | |
|---|---|
| ![City map with HUD](<img width="504" height="281" alt="FuelBurners City" src="https://github.com/user-attachments/assets/726d40ac-6531-431a-8d35-982d2da1e067" />) |
| ![Destroyed enemy tank](<img width="504" height="281" alt="FuelBurners Enemy" src="https://github.com/user-attachments/assets/b174b539-1ea3-40d9-baf9-fbd6bf002e03" />) |
| City map: gear, speed, fuel and ammo HUD, with flag counter on top | An enemy tank after a hit: smoke and fire effects |
| ![Vehicle lineup](<img width="1187" height="603" alt="FuelBurners Lineup" src="https://github.com/user-attachments/assets/112aaf14-3ed3-4a2d-9cda-71a940d98788" />) |
| ![Fuel barrel and ammo crate](<img width="504" height="281" alt="FuelBurners Supply" src="https://github.com/user-attachments/assets/cab67878-ccfa-457b-aa08-2c26b23ce442" />) |
| Vehicle lineup and a capture flag in the test scene | Fuel and ammo pickups (in progress) |

**Goal:** capture every flag on the map. Enemy tanks patrol the area, hunt you down once they spot you, and try to take flags back.

---

## Implemented mechanics

All gameplay code is in `Prototype1/Assets/Player`, `Enemy`, `GameObjects`, `UI` and `Scenes`. It's about 8,000 lines of C#. Third-party assets (art, VFX, environments) are used for visuals only.

### Vehicle physics, written from scratch: `ControlAdvanced.cs`
- **Raycast suspension** instead of `WheelCollider`. Each wheel casts down and applies a spring and damper force, clamped to a max force.
- **Lateral tire grip**, set per wheel by stiffness, grip factor and tire mass, so the tank corners instead of sliding.
- **Anti-roll forces** across axle pairs to keep a heavy vehicle stable in turns.
- **Torque curve** (`AnimationCurve`), top-speed and reverse limits, brake torque and idle braking.
- **Engine ignition** with a start-up delay. Wheel meshes spin and compress visually, even when the wheels are in the air.
- Performance work: cached transforms and input actions, a ground `LayerMask`, no `FindAction` calls per frame.

### Gearbox: `TankGearbox.cs`
- Reverse, neutral and 6 forward gears, each with its own ratio and max speed.
- **Manual or automatic** mode. Automatic shifts up and down at set fractions of each gear's max speed.
- A shift delay that briefly cuts power, like a real transmission.
- **Engine sound** (`TankEngineSound.cs`) changes clips and pitch with the gear and revs, with separate ignition and shutdown sounds.

### Fuel system: `TankFuelSystem.cs`
- Burns fuel at different rates when idling, driving and using turbo. When the tank is empty the engine shuts off and won't restart until you refuel.
- **Sloshing fuel gauge.** The tank's acceleration is fed into a shader (`_FillAmount`, `_TiltX`, `_TiltZ`), so the liquid tilts as you brake and turn.

### Combat
- **Turret and cannon aiming** (`TankTurretAimAdv.cs`, `TankCannonAim.cs`): turning-rate limits, optional traverse limits relative to the hull, and a key to lock the turret in place.
- **Firing** (`TankFiringSystem.cs`): ammo clip plus reserve, automatic reload, hold to keep firing, recoil, muzzle flash and sound.
- **High-explosive (HE) shells** (`HeShell.cs`): splash damage that gets weaker with distance (an `AnimationCurve`), found with `Physics.OverlapSphereNonAlloc` so no memory is allocated per explosion.
- **Module damage** (`TankHealth.cs`): the hull and each wheel have their own health. The tank smokes at half health, and when destroyed there's a chance the turret is blown off as a physics object.

### Enemy AI
- **Driving AI** (`TankAIController.cs`): an Idle, Patrolling and Chasing state machine over a set of patrol points. It uses the same vehicle controller and gearbox as the player.
  - Steers around obstacles using raycasts.
  - Notices when it's stuck and reverses out automatically.
  - Goes into reverse when the target is behind it, and stays in reverse until it has turned enough, so the gearbox doesn't keep switching back and forth.
- **Gunner AI** (`EnemyAIFiringSystem.cs`): spots the player with several raycasts and solves the **ballistic trajectory** to set the gun's elevation for the target's distance. It only fires when its aim is within a threshold.
- **Spawner** (`SpawningSystem.cs`): keeps a set number of enemies alive, checks a spawn point is clear (`Physics.CheckSphere`) before spawning, and listens for each enemy's death event, unsubscribing cleanly afterwards.

### Objectives and game flow
- **Flag capture** (`FlagCapture.cs`, `FlagManager.cs`): capturing and losing flags takes time and runs as coroutines that you can interrupt. The player captures flags and enemies take them back. A singleton manager listens to the C# events and triggers the win screen when every flag is captured.
- **Flip recovery** (`TankRecovery.cs`): if the tank is upside down for a while, a prompt appears and the tank smoothly rights itself.
- **Camera** (`PlayerCamera3D.cs`): a third-person camera that orbits the tank, plus a gunner sight that follows the turret, with zoom by narrowing the field of view or moving the camera forward.

### UI and systems
- HUD: gear, speedometer, fuel, ammo, turret direction indicator, aiming reticle, and flag list.
- Main menu, pause menu, settings, and a map selection screen.
- **Key rebinding** at runtime (`InputRebindingUI.cs`), saved to `PlayerPrefs` as JSON.
- **Save system** (`SaveSystem.cs`): which levels are completed is saved as JSON in `Application.persistentDataPath`.

---

## Controls

| Action | Key |
|---|---|
| Drive / steer | W A S D |
| Brake | Space |
| Engine on/off | E |
| Gear up / gear down (or reverse in automatic) / neutral | Left Shift / Left Ctrl / Z |
| Aim / fire | Mouse / Left click |
| Zoom | Right click |
| Gunner view | G |
| Lock turret | Alt |
| Headlights | L |
| Pause | Esc |

All keys can be changed in Settings.

---

## Running the project

1. Clone the repo and open the `Prototype1` folder in **Unity 6000.3.8f1** (other Unity 6 versions may work).
2. Open `Assets/Scenes/MainMenu.unity` and press Play.

Scenes: `MainMenu`, `Tutorial`, `City`, `ViewScene`.

---

## Roadmap
- Fuel and ammo pickups connected to the refuel and ammo-restock systems
- More campaign maps and enemy types
- Repairing modules in the field
- Playable build on itch.io

---

## Author
**Aibar Shakeyev**, 4th-year student at KBTU
GitHub: [AibarSh](https://github.com/AibarSh) · [Mexnikt](https://github.com/Mexnikt)
