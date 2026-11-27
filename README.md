# VR Game Factory — Voice & Sketch to Meta Quest 3 VR Pipeline

Turn **spoken game ideas** and **hand-drawn sketches** into playable **Meta Quest 3 VR games** using your favorite AI coding agent (**OpenAI Codex**, **Claude Code**, **Antigravity**, **Cursor**), **Blender MCP** (or headless Blender), and **Unity 6**.

Draw a monster, robot, dinosaur, spaceship, wand, or hat on paper — or just **talk out loud** about the VR world you want to jump into — and your AI coding agent will:
1. **Model, rig, animate, and render** 3D assets in Blender (with automatic 4-angle visual self-critique + Meta Quest 72–90 FPS poly-budget validation).
2. **Generate the entire playable VR world** in Unity 6 URP with Gorilla-Tag physical locomotion, climbing, bounce pads, slides, custom Single-Pass Instanced VR shaders, and full Mac/PC desktop testing parity.
3. **Run automated Quest 3 pre-flight verification** (Roslyn C# compile + Android IL2CPP single-class audit + OpenXR VR manifest check) before you click **Build And Run**!

---

## Prerequisites

1. **Unity 6 (`6000.6.10f1` or newer `6000.x`)** via Unity Hub, with the **Android Build Support** module (`Android SDK & NDK Tools` + `OpenJDK`).
2. **Blender 4.x or 5.x** — works both with **[Blender MCP](BLENDER_MCP_SETUP.md)** (live visual viewport!) AND **headless Blender CLI** (zero-config fallback!).
3. **Python 3.9+** (for validation & pre-flight scripts).
4. **An AI Coding Agent** — e.g. **OpenAI Codex CLI** (reads `AGENTS.md` automatically!), Claude Code, Cursor, or Antigravity.
5. *(Optional, awesome with kids!)* **Voice Dictation** — macOS Dictation (`Fn` twice), Windows Voice Typing (`Win + H`), Wispr Flow, or Codex/ChatGPT Voice so you can literally *describe your VR world out loud*!
6. *(Optional, for headset play)* **Meta Quest 3 / 3S / 2** with Developer Mode enabled + USB-C cable (see [HOW_TO_BUILD_FOR_VR.md](HOW_TO_BUILD_FOR_VR.md)).

---

## 5-Minute First-Time Setup

1. **Clone this repository**:
   ```bash
   git clone git@github.com:ap3r/vr-game-factory.git
   cd vr-game-factory
   ```
2. **Open the Unity starter shell once**:
   - Open **Unity Hub** → **Add project from disk** → select `unity-vr-game/`.
   - Wait for Unity 6 to import packages (`URP`, `OpenXR`, `Meta Quest Support`, `glTFast`, `InputSystem`) and generate `.csproj` files.
   - Click **`VR Factory → Build Starter VR World`** and press **Play** to test the Gorilla-Tag starter island on Desktop!
3. **(Optional) Connect Blender MCP**:
   - Follow the 3-minute guide in [BLENDER_MCP_SETUP.md](BLENDER_MCP_SETUP.md) so your AI agent can model live in Blender's viewport.
   - *(Even without Blender MCP, the agent can run headless Blender scripts immediately — try `blender -b --python scripts/build_example_asset.py`!)*
4. **Run the pre-flight check**:
   ```bash
   python3 scripts/verify_vr_project.py
   ```
   Confirm **`RESULT: ALL CHECKS PASSED!`**.

---

## Build ANY VR World (Voice + Drawing Workflows)

### Workflow 1: Speak Your VR World Into Existence!
Hit your dictation hotkey (or chat normally) and tell Codex / your agent:

> *"Read `AGENTS.md`. Let's make a **Zero-G Space Pirate Playground**! Put me on a giant floating asteroid base with low gravity, glowing neon jump pads between asteroids, climbable spaceship hulls, a laser grappling hook, and a giant friendly robot parrot that flies around squawking. Build the world in `WorldSceneBuilder.cs`, create any needed Blender models, validate them, and pass `python3 scripts/verify_vr_project.py`."*

Or try:
- **Dino Volcano Island**: *"Build a sunny tropical island with a giant climbable volcano, a lava slide chute down to the beach, bouncy palm-tree pads, and two dinosaurs I drew in `inbox/creatures/`!"*
- **Wizard Treehouse Academy**: *"Build a magical giant forest treehouse in the clouds with floating staircases, a broomstick glider, glowing potion cauldrons, and a spell wand from `inbox/tools/star_wand.jpg`."*
- **Candy Mountain Parkour**: *"Build a giant Gorilla-Tag parkour course made of gummy bounce pads, climbable wafer towers, and a frosting ice-slide racing back to spawn."*

### Workflow 2: Drop a Hand-Drawn Sketch into `inbox/`
1. Snap a photo of a drawing and save it to `inbox/creatures/<name>.jpg` (or `tools/`, `items/`, `structures/`).
2. Tell your AI agent:
   > *"Read `AGENTS.md`. Turn `inbox/creatures/lava_dino.jpg` into a Quest-ready animated 3D model in Blender (via Blender MCP or headless script), validate it with `scripts/validate_quest_asset.py` until PASS, visually check `work/lava_dino_sheet.png` against the drawing, place it in our Unity VR world with a fun behavior, and verify with `python3 scripts/verify_vr_project.py`."*
3. Focus Unity Editor → click **`VR Factory → Build Starter VR World`** → **`File → Build Profiles → Android → Build And Run`** → put on your Quest and meet your drawing in VR!

---

## Repository Structure

```text
vr-game-factory/
├── AGENTS.md                        # Master AI agent manual (auto-loaded by Codex!)
├── README.md                        # This guide
├── BLENDER_MCP_SETUP.md             # 3-minute Blender MCP setup for Codex / Claude / Cursor
├── HOW_TO_BUILD_FOR_VR.md           # Meta Quest 3 Developer Mode & USB-C build guide
├── inbox/                           # Drop hand-drawn sketches (.jpg) & spoken world briefs here
│   ├── world_brief.template.md      # Voice-to-VR world design brief template
│   ├── creatures/                   # Monster, animal, NPC, robot sketches + YAML template
│   ├── tools/                       # Wand, weapon, blaster, toy sketches + YAML template
│   ├── items/                       # Collectible, hat, mask, wearable sketches + YAML template
│   └── structures/                  # Building, landmark, portal sketches + YAML template
├── scripts/
│   ├── validate_quest_asset.py      # Meta Quest 72-90 FPS poly/rig/anim validator + 4-angle render + GLB export
│   ├── verify_vr_project.py         # Automated Unity 6 Roslyn compile + Quest IL2CPP + OpenXR pre-flight suite
│   ├── inspect_glb_bounds.py        # Prints exact X/Y/Z bounds of any .glb before rotating in Unity
│   └── build_example_asset.py       # Reference procedural Blender generator (rigged creature + validator)
├── work/                            # Intermediate .blend files & 4-angle critique sheets (gitignored)
├── builds/                          # Local Quest .apk builds (gitignored)
└── unity-vr-game/                   # Pre-configured Unity 6 URP + Meta Quest 3 OpenXR starter project
    └── Assets/
        ├── Shaders/                 # Single-Pass Instanced VR shaders (ToonInk, Water, WavyGrass, LightningVFX)
        ├── Scripts/Core/            # VRInput (New Input System) & HapticsHelper
        ├── Scripts/Gameplay/        # VRPlayerRig (Gorilla-Tag + Climb + Desktop), BouncySurface, SlideSurface, VRInteractable
        ├── Editor/                  # WorldSceneBuilder.cs & Quest3BuildSetup.cs (1-click menus)
        ├── XR/                      # Pre-enabled OpenXR + MetaQuestFeature settings
        └── Models/                  # Validated .glb exports (Creatures, Tools, Items, Structures, Environments)
```
