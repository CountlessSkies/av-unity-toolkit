# Ascend Visual Toolkit (com.av.unity-toolkit)

A lightweight Unity utility package to streamline workflows, optimize importing/exporting pipelines, and convert materials.

---

## Features

### glTF to URP Material Converter
This tool automatically converts materials imported via **glTFast** (which use custom glTF Shader Graphs) to Unity's native **Universal Render Pipeline (URP) Lit** shader.

- **Smart Pathing**: Converts and saves read-only embedded materials (e.g., from `.glb`, `.gltf`, `.fbx`) into a clean local subfolder named `Materials` next to the source model.
- **In-place Modifying**: Automatically modifies writable standalone `.mat` assets directly, preserving all references across your scenes and prefabs.
- **Metallic-Roughness Map Re-packing**: Translates glTF's **G=Roughness, B=Metallic** mapping into URP's **R=Metallic, A=Smoothness** mapping using temporary RenderTexture blitting, compatible with all compressed, unreadable, or embedded textures.
- **Opacity & Cutout Handling**: Restores transparency, alpha clipping, blend modes, culling, and queue parameters automatically.
- **Multiple Scopes**: Convert currently selected GameObjects/Materials, or everything in the active scene.

---

## Installation

### Method 1: Local Package (Recommended)
1. Clone or download this repository to your local drive.
2. In the Unity Editor, open the **Package Manager** (`Window > Package Manager`).
3. Click the **`+`** icon in the top-left and select **`Add package from disk...`**.
4. Browse to the cloned directory and select the `package.json` file.

### Method 2: Git URL (Directly in manifest.json)
Open your project's `Packages/manifest.json` and add the following line to the dependency block:
```json
"com.av.unity-toolkit": "https://github.com/CountlessSkies/av-unity-toolkit.git"
```

---

## How to Use

1. Open the converter window via the menu: **`Tools > Ascend Visual Toolkit > glTF to URP Material Converter`**.
2. Select one of the available modes:
   - **Convert Selected (Object / Material)**: Target your selected GameObjects (in Hierarchy/Scene) or selected Material Assets (in Project window).
   - **Convert All in Current Active Scene**: Convert every glTF material currently assigned in the active scene.

---

## Compatibility
- Unity 2021.3 LTS or newer.
- Fully compatible with Unity 6 (fixes all deprecated `FindObjectsSortMode` compiler warnings).
- Requires Universal Render Pipeline (URP).
