# Anatomy Atlas VR

Interactive 3D anatomy atlas built in Unity (URP), starting as a desktop first-person app
and designed so the same scene can later run in VR (OpenXR / Meta Quest).

## Features (v0.1)
- Free-fly first-person camera
- Hover to highlight a structure and see its name
- Click to inspect: the structure flies in front of the camera, rotate by dragging, zoom with the scroll wheel
- Info panel with the structure's name, body system and a short description
- Input-agnostic `ISelectable` interface, so VR controllers can be added without rewriting the logic

## Getting started
1. Open the project with Unity 6 (6000.5).
2. Menu **Anatomy Atlas → Criar cena de demonstração** builds `Assets/Scenes/AtlasDemo.unity`.
3. Press **Play**.

| Action | Control |
|---|---|
| Move | WASD |
| Down / up | Q / E |
| Faster | Shift |
| Look around | Hold right mouse button |
| Inspect | Left click on a structure |
| Rotate (inspect) | Drag with left mouse button |
| Zoom (inspect) | Scroll wheel |
| Back | Esc |

## Roadmap
- [ ] Replace placeholder primitives with real anatomical models (Z-Anatomy / BodyParts3D, CC BY-SA)
- [ ] Toggle body systems on/off and exploded view
- [ ] Quiz mode ("click on the left kidney")
- [ ] WebGL build playable in the browser
- [ ] VR support (XR Interaction Toolkit)

## Structure
```
Assets/Scripts/
  ISelectable.cs            input-agnostic contract for selectable structures
  SelectableStructure.cs    data + highlight for one anatomical structure
  FirstPersonController.cs  desktop camera movement
  InteractionRaycaster.cs   mouse hover/click + HUD
  InspectMode.cs            bring a structure to the camera, rotate, zoom
  Editor/AtlasSceneSetup.cs builds the demo scene from a menu item
```
