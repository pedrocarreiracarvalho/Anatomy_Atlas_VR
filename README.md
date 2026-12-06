# Anatomy Atlas

An interactive 3D atlas of the human body that runs in the browser: explore the whole body, switch
body systems on and off, open any structure to read its definition, and cut organs open to see inside.

### ▶ [Open the atlas in your browser](https://pedrocarreiracarvalho.github.io/Anatomy_Atlas_VR/)

No installation needed. Works in desktop browsers (Chrome, Edge, Firefox) and on phones and tablets
with touch controls; the first load can take a little while.

![Whole body with the body systems panel on the left](docs/images/overview.png)

## What you can do

- **Explore the whole body**: more than 1,600 named structures, from the skeleton, muscles and blood vessels to the organs, brain, nerves and eyes, all life-size and in anatomical position.
- **Show or hide body systems**: skeletal, muscular, cardiovascular, respiratory, nervous, digestive, urinary & reproductive, endocrine & lymphoid, sense organs and skin.
- **Search** for any structure by name and jump straight to it.
- **Inspect** a structure: it comes to the front so you can rotate it and zoom in, with its definition next to it.
- **Select sub-structures** inside organs: heart valves, papillary muscles, coronary arteries, the gyri of the brain, the bronchial tree, and more.
- **Cut organs open** with a cross-section that stays fixed to the organ while you turn it around, and hide parts to peel it layer by layer.
- **Ask the AI tutor** (with your own API key: Google Gemini and OpenRouter have free options, or Anthropic Claude): it answers anatomy questions and shows what it explains, opening, highlighting and cutting structures in the 3D model.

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

| Action | Mouse / keyboard | Touch |
|---|---|---|
| Rotate around the body | Drag with the left button | Drag with one finger |
| Zoom | Mouse wheel | Pinch |
| Pan | Drag with the right button (or `Shift` + left drag) | Drag with two fingers |
| Move the view centre | `W` `A` `S` `D`, `Q` / `E` (hold `Shift` to go faster) | – |
| Show / hide a body system | Click it in the list on the left | **Menu** button, then tap it |
| Search | `Ctrl+F`, or click the search box | **Menu** button, then the search box |
| Inspect a structure | Click it | Tap it |

### Inspecting a structure

| Action | Mouse / keyboard | Touch |
|---|---|---|
| Rotate | Drag with the left button | Drag with one finger |
| Zoom | Mouse wheel | Pinch |
| Select a part (inside organs) | Click it without dragging | Tap it |
| Cross-section on / off | `C` | **Cross-section** button |
| Move the cut | `Shift` + mouse wheel, or `↑` / `↓` | **Cut −** / **Cut +** buttons |
| New cut facing the current view | `V` | **Align cut** button |
| Hide the selected part / show all parts | `H` / `R` | **Hide part** / **Show all** buttons |
| Back to the whole body | `Esc` | **Back** button |

The actions are also available as buttons in the bar at the bottom of the screen. On narrow screens the
side panel folds away behind the **Menu** button and the information card moves to the bottom.

## AI tutor

Click **Ask AI**, open **Settings**, choose a provider and paste your API key:

| Provider | Cost | Get a key |
|---|---|---|
| Google Gemini | Free tier available | [Google AI Studio](https://aistudio.google.com/) → *Get API key* |
| OpenRouter | Free models available (`openrouter/free` or models ending in `:free`) | [openrouter.ai/keys](https://openrouter.ai/settings/keys) |
| Anthropic Claude | Paid, usage-based | [console.anthropic.com](https://console.anthropic.com/) |

Then ask things like *"Show me the valves of the heart"*, *"Which muscles flex the elbow?"* or
*"Where is the motor cortex?"*: the tutor answers and drives the atlas (search, show, highlight,
body systems, cross-section). You can change the model for each provider in Settings.

- The key is sent only from your browser to the provider you chose, never to any other server.
- Anyone with access to your browser could read the key: use a key with a spending limit, and leave
  *Remember the key on this device* unticked on shared computers.
- Free tiers have rate limits, and some free models are less reliable at using the atlas tools.
  On Google's free tier, prompts may be used to improve Google's products.
- The tutor is for learning anatomy, not for medical advice.

## Credits

- Anatomical models: **BodyParts3D**, © The Database Center for Life Science, licensed under
  [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  ([license](https://dbarchive.biosciencedbc.jp/en/bodyparts3d/lic.html)). The meshes were merged,
  rescaled and re-oriented for this atlas.
- Definitions: **UBERON** anatomy ontology ([obophenotype/uberon](https://github.com/obophenotype/uberon)),
  licensed under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Source tags were removed from the texts.

Built with Unity 6 (URP, UI Toolkit).
