# Blender MCP Setup Guide (3 Minutes)

**VR Game Factory** supports **two ways** for your AI coding agent to drive Blender:
1. **Blender MCP (Live Interactive Viewport)** — watch your 3D creatures & worlds appear live in Blender as the agent builds them, take live viewport screenshots, and sculpt interactively!
2. **Headless Blender Python CLI (Zero-Config Fallback)** — works automatically with zero plugins (`blender -b --python scripts/build_my_asset.py`).

Both paths finish by running `scripts/validate_quest_asset.py` to guarantee **Meta Quest 3 72–90 FPS** compliance and render a 4-angle critique sheet (`work/<id>_sheet.png`).

---

## Step 1: Install `uv` & Blender

1. Install **Blender 4.x or 5.x** from [blender.org](https://www.blender.org/download/).
2. Install `uv` (Python package runner used to launch the `blender-mcp` server):
   - **macOS / Linux**: `curl -LsSf https://astral.sh/uv/install.sh | sh`
   - **Windows (PowerShell)**: `powershell -ExecutionPolicy ByPass -c "irm https://astral.sh/uv/install.ps1 | iex"`

---

## Step 2: Install the Blender MCP Add-on Inside Blender

1. Download `addon.py` from the open-source [ahujasid/blender-mcp](https://github.com/ahujasid/blender-mcp) repository.
2. Open **Blender** → **Edit → Preferences → Add-ons → Install from Disk...** → pick `addon.py`.
3. Enable **"Interface: Blender MCP"**.
4. In Blender's 3D Viewport, press **`N`** to open the right sidebar → click the **BlenderMCP** tab → click **Connect to Claude / Start Server** (runs locally on port `9876`).

---

## Step 3: Register `blender-mcp` in Your Coding Agent

### OpenAI Codex CLI (`~/.codex/config.toml`)
Add this block to `~/.codex/config.toml`:
```toml
[mcp_servers.blender]
command = "uvx"
args = ["blender-mcp"]
```

### Claude Code
```bash
claude mcp add blender -- uvx blender-mcp
```

### Cursor / Antigravity (`mcp_config.json`)
```json
{
  "mcpServers": {
    "blender": {
      "command": "uvx",
      "args": ["blender-mcp"]
    }
  }
}
```

---

## Step 4: Test It!

With Blender open and BlenderMCP started, ask your agent:
> *"Check if Blender MCP is connected. Build a chunky stylized treasure chest with glowing cyan gems, save to `work/test_chest.blend`, validate it with `scripts/validate_quest_asset.py --id test_chest --tier prop --height 0.9 --out unity-vr-game/Assets/Models/Items/test_chest.glb`, and inspect `work/test_chest_sheet.png`."*

### No Blender MCP? No Problem!
You can run the exact same pipeline headlessly without opening Blender at all:
```bash
# macOS
/Applications/Blender.app/Contents/MacOS/Blender -b --python scripts/build_example_asset.py

# Linux / Windows (with blender on PATH)
blender -b --python scripts/build_example_asset.py
```
Check `work/example_slime_sheet.png` and `work/example_slime_report.json`!
