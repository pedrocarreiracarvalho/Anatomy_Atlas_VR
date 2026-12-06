# Anatomy Atlas

An interactive 3D atlas of the human body that runs in the browser: explore the whole body, switch
body systems on and off, open any structure to read its definition, and cut organs open to see inside.

### ▶ [Open the atlas in your browser](https://pedrocarreiracarvalho.github.io/Anatomy_Atlas_VR/)

No installation needed. Works best in a desktop browser (Chrome, Edge or Firefox); the first load can
take a little while.

![Whole body with the body systems panel on the left](docs/images/overview.png)

## What you can do

- **Explore the whole body**: more than 1,600 named structures, from the skeleton, muscles and blood vessels to the organs, brain, nerves and eyes, all life-size and in anatomical position.
- **Show or hide body systems**: skeletal, muscular, cardiovascular, respiratory, nervous, digestive, urinary & reproductive, endocrine & lymphoid, sense organs and skin.
- **Search** for any structure by name and jump straight to it.
- **Inspect** a structure: it comes to the front so you can rotate it and zoom in, with its definition next to it.
- **Select sub-structures** inside organs: heart valves, papillary muscles, coronary arteries, the gyri of the brain, the bronchial tree, and more.
- **Cut organs open** with a cross-section that stays fixed to the organ while you turn it around, and hide parts to peel it layer by layer.

![Muscular system](docs/images/muscular.png)

**Inspecting the heart:** the coronary arteries and veins on the surface, and the same heart with the
cross-section on, showing the chambers, valves and papillary muscles inside.

<p>
  <img src="docs/images/heart_before_cut.png" alt="Heart in inspect mode, with the coronary vessels" width="49%">
  <img src="docs/images/heart-mitral-valve.png" alt="Cross-section of the heart showing the valves and papillary muscles" width="49%">
</p>

**Selecting parts inside an organ:** hovering over the brain highlights each gyrus and shows its name.

![Brain with the left superior frontal gyrus highlighted](docs/images/brain_yellow_indication.png)

## How to use it

### Exploring

| Action | Control |
|---|---|
| Move | `W` `A` `S` `D` |
| Down / up | `Q` / `E` |
| Move faster | Hold `Shift` |
| Look around | Hold the right mouse button and move the mouse |
| Show / hide a body system | Click it in the list on the left |
| Search | `Ctrl+F`, or click the search box, then click a result |
| Inspect a structure | Click it |

### Inspecting a structure

| Action | Control |
|---|---|
| Rotate | Drag with the left mouse button |
| Zoom | Mouse wheel |
| Select a part (inside organs) | Click it without dragging |
| Cross-section on / off | `C` |
| Move the cut | `Shift` + mouse wheel, or `↑` / `↓` |
| New cut facing the current view | `V` |
| Hide the selected part / show all parts | `H` / `R` |
| Back to the whole body | `Esc` |

The same actions are also available as buttons in the bar at the bottom of the screen.

## Credits

- Anatomical models: **BodyParts3D**, © The Database Center for Life Science, licensed under
  [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  ([license](https://dbarchive.biosciencedbc.jp/en/bodyparts3d/lic.html)). The meshes were merged,
  rescaled and re-oriented for this atlas.
- Definitions: **UBERON** anatomy ontology ([obophenotype/uberon](https://github.com/obophenotype/uberon)),
  licensed under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Source tags were removed from the texts.

Built with Unity 6 (URP, UI Toolkit).
