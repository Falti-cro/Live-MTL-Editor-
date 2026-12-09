# Live MTL Editor

A Windows desktop application for editing Wavefront OBJ/MTL materials with a live 3D preview.

## First milestone

- Open an OBJ file and its referenced MTL file.
- Load referenced texture maps from disk.
- Display the model in an interactive 3D viewport.
- Edit material properties and see changes immediately.
- Save the edited MTL without modifying the OBJ.
- Keep material assignment tied to the OBJ's `usemtl` declarations.

## Technology

- C# / .NET 8 Windows desktop application (WPF)
- WebView2 for the embedded Three.js viewport
- Three.js OBJLoader and MTLLoader for model preview
- A C# MTL parser/writer for preserving and exporting material definitions

## Build

Open `LiveMtlEditor.sln` in Visual Studio 2022 with the .NET desktop development workload installed.

The WebView2 Runtime is required on the target Windows machine.

## Initial supported material properties

Classic Wavefront MTL:
- `Ka`, `Kd`, `Ks`, `Ke`
- `Ns`, `d`, `Tr`, `illum`
- `map_Ka`, `map_Kd`, `map_Ks`, `map_Ke`, `map_d`, `bump`, `disp`

Common PBR extensions:
- `Pr` (roughness)
- `Pm` (metallic)
- `norm` (normal map)

Unknown MTL statements should be preserved when saving, rather than silently discarded.
