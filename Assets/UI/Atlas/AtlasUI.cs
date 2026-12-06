using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AnatomyAtlas
{
    /// <summary>
    /// Atlas-style interface built with UI Toolkit (AtlasUI.uxml / AtlasUI.uss):
    /// sidebar with search and body-system toggles, info card, context toolbar and hover tooltip.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class AtlasUI : MonoBehaviour
    {
        [SerializeField] private InspectMode inspect;
        [SerializeField] private InteractionRaycaster raycaster;
        [SerializeField] private SystemToggles systems;
        [SerializeField] private Transform body;
        [SerializeField] private int maxResults = 40;

        private static AtlasUI instance;

        private VisualElement root, atlasRoot, infoCard, toolbar, systemList, systemsSection;
        private ScrollView results, infoScroll;
        private Label breadcrumb, infoTitle, infoBody, tooltip, placeholder;
        private TextField search;

        private bool searchFocused;
        private List<SelectableStructure> all = new List<SelectableStructure>();
        private readonly Dictionary<string, VisualElement> systemRows = new Dictionary<string, VisualElement>();
        private ISelectable shownInfo;
        private int toolbarState = -1;
        private SelectableStructure pendingFocus;

        /// <summary>True while the user is typing in any text field (camera keys are ignored).</summary>
        public static bool IsTyping => instance != null && instance.AnyTextFieldFocused();

        private bool AnyTextFieldFocused()
        {
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            for (var e = focused; e != null; e = e.parent)
                if (e is TextField) return true;
            return false;
        }

        /// <summary>True if a screen point (Input System coordinates, origin bottom-left) is over the UI.</summary>
        public static bool IsPointerOverUI(Vector2 screenPoint)
        {
            if (instance == null || instance.root == null || instance.root.panel == null) return false;
            var panelPos = RuntimePanelUtils.ScreenToPanel(instance.root.panel,
                new Vector2(screenPoint.x, Screen.height - screenPoint.y));
            return instance.root.panel.Pick(panelPos) != null;
        }

        /// <summary>Used by the editor scene builder.</summary>
        public void Configure(InspectMode inspectMode, InteractionRaycaster ray, SystemToggles toggles, Transform bodyRoot)
        {
            inspect = inspectMode;
            raycaster = ray;
            systems = toggles;
            body = bodyRoot;
        }

        private void Awake()
        {
            // Scale the UI by screen density, so it is readable on high-DPI phones and laptops
            var doc = GetComponent<UIDocument>();
            if (doc.panelSettings != null)
            {
                var ps = Instantiate(doc.panelSettings);
                float dpi = Screen.dpi;
                float scale = dpi > 0f
                    ? dpi / 96f
                    : (Application.isMobilePlatform ? Mathf.Min(Screen.width, Screen.height) / 400f : 1f);
                ps.scaleMode = PanelScaleMode.ConstantPixelSize;
                ps.scale = Mathf.Clamp(scale, 1f, 4f);
                doc.panelSettings = ps;
            }
        }

        private void OnEnable() => instance = this;

        private void OnDisable()
        {
            if (instance == this) instance = null;
        }

        private void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;

            // Make the document root fill the screen (normally done by Unity's default theme)
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;

            // Runtime UI has no default font without Unity's theme: use the built-in one
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(font));

            infoCard = root.Q("infoCard");
            toolbar = root.Q("toolbar");
            systemList = root.Q("systemList");
            systemsSection = root.Q("systemsSection");
            results = root.Q<ScrollView>("results");
            infoScroll = root.Q<ScrollView>("infoScroll");
            breadcrumb = root.Q<Label>("breadcrumb");
            infoTitle = root.Q<Label>("infoTitle");
            infoBody = root.Q<Label>("infoBody");
            tooltip = root.Q<Label>("tooltip");
            placeholder = root.Q<Label>("searchPlaceholder");
            search = root.Q<TextField>("searchField");

            foreach (var sv in new[] { results, infoScroll, root.Q<ScrollView>("systemList") })
            {
                if (sv == null) continue;
                sv.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            }

            // The Input System's UI "Navigate" action is bound to WASD/arrows: without this, pressing W
            // would move keyboard focus into the search box and the next letters would be typed there.
            root.RegisterCallback<NavigationMoveEvent>(e =>
            {
                e.StopImmediatePropagation();
                root.focusController?.IgnoreEvent(e);
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(e =>
            {
                if (!AnyTextFieldFocused()) { e.StopImmediatePropagation(); root.focusController?.IgnoreEvent(e); }
            }, TrickleDown.TrickleDown);

            search.RegisterValueChangedCallback(e => OnSearch(e.newValue));
            search.RegisterCallback<FocusInEvent>(_ => searchFocused = true);
            search.RegisterCallback<FocusOutEvent>(_ => searchFocused = false);
            search.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape) { search.value = ""; search.Blur(); }
            }, TrickleDown.TrickleDown);

            root.Q<Button>("allButton").clicked += () => { systems?.SetAll(true); RefreshSystemRows(); };
            root.Q<Button>("noneButton").clicked += () => { systems?.SetAll(false); RefreshSystemRows(); };

            atlasRoot = root.Q("root");
            root.Q<Button>("menuButton").clicked += () => atlasRoot.ToggleInClassList("sidebar-open");
            atlasRoot.RegisterCallback<GeometryChangedEvent>(_ => UpdateCompact());

            if (body != null) all = body.GetComponentsInChildren<SelectableStructure>(true).ToList();
            BuildSystems();

            // AI tutor (added at runtime, so existing scenes need no changes)
            var agent = GetComponent<AtlasAgent>();
            if (agent == null) agent = gameObject.AddComponent<AtlasAgent>();
            agent.Init(this, inspect, systems, all);
            var chat = GetComponent<AtlasChatUI>();
            if (chat == null) chat = gameObject.AddComponent<AtlasChatUI>();
            chat.Init(root, atlasRoot, agent);
        }

        private void Update()
        {
            if (root == null || inspect == null) return;

            if (pendingFocus != null && !inspect.IsInspecting)
            {
                var p = pendingFocus;
                pendingFocus = null;
                BeginFocus(p);
            }

            var kb = Keyboard.current;
            if (kb != null && !searchFocused && kb.fKey.wasPressedThisFrame && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed))
                search.Focus();

            // Clicking/tapping in the 3D view takes the keyboard away from text fields
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame && AnyTextFieldFocused() && !IsPointerOverUI(pointer.position.ReadValue()))
                (root.panel.focusController.focusedElement as Focusable)?.Blur();

            // While there is a search query, the results take the place of the systems list
            bool searching = !string.IsNullOrWhiteSpace(search.value);
            systemsSection.EnableInClassList("hidden", systems == null || inspect.IsInspecting || searching);
            UpdateInfo();
            UpdateToolbar();
            UpdateTooltip();
        }

        // ---------- body systems ----------

        private void BuildSystems()
        {
            systemList.Clear();
            systemRows.Clear();
            if (systems == null) return;

            foreach (var entry in systems.Entries)
            {
                string sys = entry.name;
                var row = new VisualElement();
                row.AddToClassList("system-row");

                var dot = new VisualElement();
                dot.AddToClassList("system-dot");
                dot.AddToClassList(DotClass(sys));

                var name = new Label(sys);
                name.AddToClassList("system-name");

                var count = new Label(entry.root != null ? entry.root.transform.childCount.ToString() : "");
                count.AddToClassList("system-count");

                var check = new VisualElement();
                check.AddToClassList("system-check");

                row.Add(dot);
                row.Add(name);
                row.Add(count);
                row.Add(check);
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    systems.SetVisible(sys, !systems.IsVisible(sys));
                    RefreshSystemRows();
                });
                systemList.Add(row);
                systemRows[sys] = row;
            }
            RefreshSystemRows();
        }

        public void RefreshSystems() => RefreshSystemRows();

        private void RefreshSystemRows()
        {
            if (systems == null) return;
            foreach (var kv in systemRows)
            {
                bool on = systems.IsVisible(kv.Key);
                kv.Value.EnableInClassList("system-row--on", on);
                kv.Value.EnableInClassList("system-row--off", !on);
            }
        }

        private static string DotClass(string system)
        {
            string s = system.ToLowerInvariant();
            if (s.StartsWith("skeletal")) return "dot--skeletal";
            if (s.StartsWith("muscular")) return "dot--muscular";
            if (s.StartsWith("cardio")) return "dot--cardiovascular";
            if (s.StartsWith("respiratory")) return "dot--respiratory";
            if (s.StartsWith("nervous")) return "dot--nervous";
            if (s.StartsWith("digestive")) return "dot--digestive";
            if (s.StartsWith("urinary")) return "dot--urinary";
            if (s.StartsWith("endocrine")) return "dot--endocrine";
            if (s.StartsWith("sense")) return "dot--sense";
            if (s.StartsWith("skin")) return "dot--skin";
            return "dot--other";
        }

        // ---------- search ----------

        private void OnSearch(string query)
        {
            placeholder.EnableInClassList("hidden", !string.IsNullOrEmpty(query));
            results.Clear();
            if (string.IsNullOrWhiteSpace(query))
            {
                results.AddToClassList("hidden");
                return;
            }
            results.RemoveFromClassList("hidden");

            var terms = query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var matches = all
                .Where(s => s != null && terms.All(t => s.DisplayName.ToLowerInvariant().Contains(t)))
                .OrderBy(s => s.DisplayName.Length)
                .Take(maxResults)
                .ToList();

            if (matches.Count == 0)
            {
                var empty = new Label("No structures found");
                empty.AddToClassList("results-empty");
                results.Add(empty);
                return;
            }

            foreach (var m in matches)
            {
                var row = new VisualElement();
                row.AddToClassList("result-row");
                var name = new Label(m.DisplayName);
                name.AddToClassList("result-name");
                var meta = new Label(string.IsNullOrEmpty(m.PartOf) ? m.BodySystem : m.PartOf + "  ·  " + m.BodySystem);
                meta.AddToClassList("result-meta");
                row.Add(name);
                row.Add(meta);
                var target = m;
                row.RegisterCallback<ClickEvent>(_ => Focus(target));
                results.Add(row);
            }
        }

        /// <summary>Narrow screens (phones): sidebar becomes a drawer opened by the Menu button.</summary>
        private void UpdateCompact()
        {
            bool compact = atlasRoot.resolvedStyle.width < 820f;
            if (compact == atlasRoot.ClassListContains("compact")) return;
            atlasRoot.EnableInClassList("compact", compact);
            atlasRoot.RemoveFromClassList("sidebar-open");
            toolbarState = -1;
        }

        /// <summary>Shows a structure from the search results: makes its system visible and inspects it.</summary>
        public void Focus(SelectableStructure s)
        {
            if (s == null) return;
            search.Blur();
            atlasRoot?.RemoveFromClassList("sidebar-open");
            if (systems != null)
            {
                systems.SetVisible(s.BodySystem, true);
                RefreshSystemRows();
            }
            if (inspect.IsInspecting)
            {
                pendingFocus = s;
                inspect.End();
                return;
            }
            BeginFocus(s);
        }

        private void BeginFocus(SelectableStructure s)
        {
            SelectableStructure organ = null;
            if (!string.IsNullOrEmpty(s.PartOf) && s.transform.parent != null)
                organ = s.transform.parent.GetComponentInParent<SelectableStructure>();

            if (organ != null)
            {
                inspect.Begin(organ);
                inspect.SelectPart(s);
            }
            else inspect.Begin(s);
        }

        // ---------- info card ----------

        private void UpdateInfo()
        {
            ISelectable s = inspect.IsInspecting && !inspect.IsReturning ? (inspect.SelectedPart ?? inspect.Current) : null;
            if (ReferenceEquals(s, shownInfo)) return;
            shownInfo = s;

            infoCard.EnableInClassList("hidden", s == null);
            if (s == null) return;

            string crumb = string.IsNullOrEmpty(s.BodySystem) ? "" : s.BodySystem.ToUpperInvariant() + " SYSTEM";
            if (!string.IsNullOrEmpty(s.PartOf)) crumb += (crumb.Length > 0 ? "   ›   " : "") + s.PartOf.ToUpperInvariant();
            breadcrumb.text = crumb;
            infoTitle.text = s.DisplayName;
            infoBody.text = s.Description;
            infoScroll.scrollOffset = Vector2.zero;
        }

        // ---------- toolbar ----------

        private void UpdateToolbar()
        {
            bool touch = PointerInput.IsTouchDevice;
            int state = touch ? 16 : 0;
            if (inspect.IsInspecting)
                state |= 1 | (inspect.SectionActive ? 2 : 0) | (inspect.SelectedPart != null ? 4 : 0) | (inspect.HiddenPartCount > 0 ? 8 : 0);
            if (state == toolbarState) return;
            toolbarState = state;
            toolbar.Clear();

            if (!inspect.IsInspecting)
            {
                if (touch)
                {
                    AddChip("Drag", "Rotate");
                    AddChip("Pinch", "Zoom");
                    AddChip("Two fingers", "Pan");
                    AddChip("Tap", "Inspect");
                }
                else
                {
                    AddChip("Drag", "Rotate");
                    AddChip("Right drag", "Pan");
                    AddChip("Scroll", "Zoom");
                    AddChip("WASD", "Move");
                    AddChip("Click", "Inspect");
                    AddChip("Ctrl+F", "Search");
                }
                return;
            }

            AddChip("Drag", "Rotate");
            AddChip(touch ? "Pinch" : "Scroll", "Zoom");
            AddChip(touch ? "Tap" : "Click", "Select part");
            AddTool(touch ? "" : "C", "Cross-section", inspect.SectionActive, inspect.ToggleSection);
            if (inspect.SectionActive)
            {
                if (touch)
                {
                    AddTool("", "Cut −", false, () => inspect.NudgeSection(-0.01f));
                    AddTool("", "Cut +", false, () => inspect.NudgeSection(0.01f));
                }
                else AddChip("Shift+Scroll", "Move cut");
                AddTool(touch ? "" : "V", "Align cut", false, inspect.AlignSectionToView);
            }
            if (inspect.SelectedPart != null) AddTool(touch ? "" : "H", "Hide part", false, inspect.HideSelectedPart);
            if (inspect.HiddenPartCount > 0) AddTool(touch ? "" : "R", $"Show all ({inspect.HiddenPartCount})", false, inspect.ShowAllParts);
            AddTool(touch ? "" : "Esc", "Back", false, inspect.End);
        }

        private void AddChip(string key, string text)
        {
            var chip = new VisualElement();
            chip.AddToClassList("chip");
            var k = new Label(key);
            k.AddToClassList("chip-key");
            var t = new Label(text);
            t.AddToClassList("chip-text");
            chip.Add(k);
            chip.Add(t);
            toolbar.Add(chip);
        }

        private void AddTool(string key, string text, bool active, Action onClick)
        {
            var tool = new VisualElement();
            tool.AddToClassList("tool-button");
            tool.EnableInClassList("tool-button--active", active);
            if (!string.IsNullOrEmpty(key))
            {
                var k = new Label(key);
                k.AddToClassList("chip-key");
                tool.Add(k);
            }
            tool.Add(new Label(text));
            tool.RegisterCallback<ClickEvent>(_ => onClick());
            toolbar.Add(tool);
        }

        // ---------- tooltip ----------

        private void UpdateTooltip()
        {
            var hovered = raycaster != null ? raycaster.Hovered : null;
            var mouse = Mouse.current;
            if (hovered == null || mouse == null || root.panel == null)
            {
                tooltip.AddToClassList("hidden");
                return;
            }
            tooltip.text = hovered.DisplayName;
            tooltip.RemoveFromClassList("hidden");

            Vector2 mp = UnityEngine.Cursor.lockState == CursorLockMode.Locked
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : mouse.position.ReadValue();
            Vector2 p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mp.x, Screen.height - mp.y));
            tooltip.style.translate = new Translate(new Length(p.x + 16f), new Length(p.y + 14f));
        }
    }
}
