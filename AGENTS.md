# AGENTS.md — VR Game Factory Operating Manual (Codex / Claude Code / Antigravity)

This repository is a **Voice-to-VR-World & Drawing-to-3D Game Factory** targeting **Meta Quest 3 / 3S / 2** (with full Mac/PC desktop testing parity) built on **Blender (Blender MCP or Headless CLI) + Unity 6 URP**.

Read this entire guide before building assets, generating scenes, or editing C#.

---

## 1. The Core Loop (Voice + Drawings → Playable VR World)

A creator (or kid!) interacts with you in **natural spoken voice or plain English** (via Wispr Flow, macOS/Windows Dictation, ChatGPT/Codex Voice, or chat) and optionally drops hand-drawn sketches into `inbox/`:

1. **Capture the Spoken World Vision**
   - Listen to the user's natural description of the VR game they want (e.g., *Dino Volcano Park*, *Zero-G Space Pirates*, *Wizard Treehouse*, *Candy Mountain Sledding*, *Underwater Coral Reef*, *Monster Hunter Forest*).
   - Summarize it cleanly into `inbox/world_brief.md` (using `inbox/world_brief.template.md`) so future turns stay aligned.
   - Ask 2–3 quick clarifying questions ONLY if truly needed (e.g., Gorilla-Tag arm pushing vs thumbstick movement, daytime vs glowing dark world, combat vs cozy exploration). Otherwise bias toward **building a playable slice fast**!

2. **Turn Drawings (or Descriptions) into Quest-Ready 3D Models in Blender**
   - **Mode A — Blender MCP (Interactive / Live Viewport)**: If `blender-mcp` is connected, build meshes/rigs directly in the live Blender session, save to `work/<id>.blend`, then run `scripts/validate_quest_asset.py` to enforce Quest 72–90 FPS budgets, render the 4-angle critique sheet (`work/<id>_sheet.png`), and export `unity-vr-game/Assets/Models/<Category>/<id>.glb`.
   - **Mode B — Headless Blender Python CLI (Zero-Config Fallback)**: Write a reproducible procedural script `scripts/build_<id>.py` (use `scripts/build_example_asset.py` as your template) and execute it headlessly:
     ```bash
     # macOS
     /Applications/Blender.app/Contents/MacOS/Blender -b --python scripts/build_<id>.py
     # Linux / Windows
     blender -b --python scripts/build_<id>.py
     ```
   - **Mandatory Visual Self-Critique (Up to 3 Rounds)**:
     - Always inspect `work/<id>_report.json` (`"status": "PASS"`, `0` errors) AND visually inspect `work/<id>_sheet.png` side-by-side against the user's drawing!
     - Never hand off a broken silhouette, floating mesh, or over-budget model.

3. **Check Actual `.glb` Bounds Before Rotating in Unity**
   - Never guess `±90°` equip rotations for held tools, wands, blasters, bows, or hats!
   - Run:
     ```bash
     python3 scripts/inspect_glb_bounds.py unity-vr-game/Assets/Models/Tools/<id>.glb
     ```
   - Use the exact X/Y/Z extents to position grips and align forward/up axes cleanly in VR hands.

4. **Generate / Evolve the Unity 6 VR World Procedurally**
   - Edit `unity-vr-game/Assets/Editor/WorldSceneBuilder.cs` (and modular C# gameplay scripts in `unity-vr-game/Assets/Scripts/`) so the entire world rebuilds deterministically with **one menu click**: **`VR Factory → Build Starter VR World`** (rename the menu label to match the user's game if you like!).
   - Reuse the built-in VR starter primitives:
     - `VRPlayerRig` (Gorilla-Tag arm pushing + optional thumbstick toggle + pinch-climbing + desktop WASD parity)
     - `ClimbableSurface` (drop on trees, cliffs, walls, ladders, towers)
     - `BouncySurface` (drop on mushrooms, jump pads, trampolines, geysers)
     - `SlideSurface` (drop on ice chutes, water slides, sand dunes, rainbow ramps)
     - `VRInteractable` (VR physical hand-touch + Right B + Desktop `E`)
     - Single-Pass Instanced VR shaders (`VRFactory/ToonInk`, `VRFactory/Water`, `VRFactory/WavyGrass`, `VRFactory/LightningVFX`)

5. **Run the Automated Pre-Flight Verification Suite (MANDATORY)**
   - **NEVER** launch Unity batchmode while `unity-vr-game/Temp/UnityLockfile` exists (Unity Editor is open).
   - Instead, ALWAYS run:
     ```bash
     python3 scripts/verify_vr_project.py
     ```
   - It auto-discovers Unity 6's bundled Roslyn compiler across macOS, Windows, and Linux and verifies C# compilation + Quest 3 IL2CPP safety without touching the open Editor. Require **exit code 0 (`RESULT: ALL CHECKS PASSED!`)**.

6. **Hand Off to the Human**
   - Tell the human to focus Unity 6 Editor and click:
     1. **`VR Factory → Build Starter VR World`**
     2. *(First time only)* **`VR Factory → Setup Quest 3 OpenXR & Android`**
     3. **`File → Build Profiles → Android → Build And Run`** (to sideload onto Meta Quest 3) — or press **Play** for instant Desktop testing!

---

## 2. Meta Quest 3 Performance & Art Style Budgets (72–90 FPS)

Every `.glb` exported into `unity-vr-game/Assets/Models/` MUST pass `scripts/validate_quest_asset.py` with `"status": "PASS"` and `0` errors:

| Tier | Max Tris | Max Materials | Rig Required? | Grounded (`Z = 0`)? |
| :--- | :---: | :---: | :---: | :---: |
| `mob` | ≤ 3,500 | 2 | Yes (`Root` bone + 4 NLA clips) | Yes |
| `boss` | ≤ 6,500 | 2 | Yes (`Root` bone + 4 NLA clips) | Yes |
| `weapon` / tool | ≤ 1,200 | 2 | No (`GripPoint` + `HitTip` empties) | No |
| `item` / wearable | ≤ 600 | 2 | No | No |
| `prop` | ≤ 800 | 2 | No | Yes |
| `structure` | ≤ 4,500 | 3 | No | Yes |

- **Art Style**: Bold, chunky, stylized low-poly silhouettes using flat vertex colors (`COLOR_0`, Roughness `0.85`, Metallic `0.0`) with `M_ToonBody` + optional `M_ToonEmissive` (for glowing eyes, crystals, portals, lasers). This keeps draw calls tiny and looks crisp in VR!
- **Required Creature Animations (24 fps NLA tracks)**: `Idle_Bounce`, `Run_Loop`, `Attack_Telegraph`, `Defeat_Pop`.
- **Zero Per-Frame Heap Allocations**: Never allocate (`new`, LINQ, `FindObjectsByType`, `GameObject.Find`) inside `Update()` or `FixedUpdate()`. Use `Physics.OverlapSphereNonAlloc` with pre-allocated buffers.

---

## 3. Hard-Won Meta Quest 3 / Unity 6 IL2CPP Guardrails

Breaking ANY of these will cause silent Quest crashes, frozen controls, or a 2D flat-panel launch:

1. **One Scene `MonoBehaviour` Per `.cs` File (CRITICAL FOR ANDROID IL2CPP)**
   - Every `MonoBehaviour` attached to a GameObject via `AddComponent<T>()` MUST live in its own identically named `.cs` file (`Foo.cs` for `class Foo : MonoBehaviour`). Putting multiple `MonoBehaviour` classes in one `.cs` file corrupts Android IL2CPP `level0` scene deserialization!
   - Audited automatically by `scripts/verify_vr_project.py`.

2. **New Input System Only (Never Legacy `UnityEngine.Input`)**
   - Quest OpenXR builds with `Active Input Handling = Input System Package (New)` (without `ENABLE_LEGACY_INPUT_MANAGER`).
   - Always use `VRInput` (`VRFactory.Core`) for desktop controls and `UnityEngine.XR.InputDevices` for VR controllers. Never call `Input.GetKey*` or `Input.GetAxis*` directly!
   - Audited automatically by `scripts/verify_vr_project.py`.

3. **Single Per-Frame XR Button Poll**
   - Read XR controller buttons ONCE per frame in `VRPlayerRig.PollXRInputsOncePerFrame()` and expose properties (`RightTriggerDown`, `RightPrimaryDown`, `RightSecondaryDown`, `LeftGripHeld`, etc.). Never poll `TryGetFeatureValue` independently across multiple scripts or they will swallow each other's button edges!

4. **Scene Rebuild Order (`NewScene()` FIRST!)**
   - In `WorldSceneBuilder.cs`, ALWAYS call `EditorSceneManager.NewScene(...)` **before** loading ScriptableObjects, Prefabs, or Materials. `NewScene(Single)` triggers `UnloadUnusedAssets()` and will null out references loaded beforehand!

5. **Keep `MetaQuestFeature` Enabled**
   - `unity-vr-game/Assets/XR/Settings/OpenXR Package Settings.asset` MUST keep `MetaQuestFeature` with `m_enabled: 1` so Quest launches into full immersive VR instead of a 2D browser window.
   - Audited automatically by `scripts/verify_vr_project.py`.

6. **Tight Hitboxes & Underground Cave Safety**
   - Never slap oversized `BoxCollider`s on trees, cliffs, or decorative props; fit trunk/body colliders tightly so Gorilla-Tag arm pushing and climbing feel crisp.
   - If you carve an underground cave beneath a terrain mesh, ignore terrain raycasts/heightmap clamping that are `> 3.5m` above the player/creature, and cap cave darkness zones by vertical height (`y <= caveFloorY + maxCaveHeight`) so walking on the hillside above stays bright!

7. **Multiplayer-Ready Habits**
   - Use stable lowercase string IDs (`"slime_king"`, `"bubble_wand"`) instead of scene references, keep game state decoupled from input/visuals, and avoid hardcoding `Camera.main` in world interactables so co-op multiplayer (Unity Netcode for GameObjects) plugs in cleanly later.

8. **Fast Searches & Portable Scripts**
   - Always exclude `unity-vr-game/Library/` and `unity-vr-game/Temp/` when searching.
   - Never hardcode personal home directories in scripts — always compute `ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))`.
