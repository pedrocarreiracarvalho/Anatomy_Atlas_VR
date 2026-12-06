using UnityEngine;
using UnityEngine.UIElements;

namespace AnatomyAtlas
{
    /// <summary>Chat panel for the AI tutor (elements defined in AtlasUI.uxml). Created at runtime by AtlasUI.</summary>
    public class AtlasChatUI : MonoBehaviour
    {
        private AtlasAgent agent;
        private VisualElement atlasRoot, panel, settings, rememberRow, providerRow;
        private Label keyHint;
        private ScrollView messages;
        private Label busy;
        private TextField input, keyField, modelField;
        private bool remember;

        public static bool IsOpen { get; private set; }

        public void Init(VisualElement root, VisualElement atlasRootElement, AtlasAgent atlasAgent)
        {
            agent = atlasAgent;
            atlasRoot = atlasRootElement;
            panel = root.Q("chatPanel");
            settings = root.Q("chatSettings");
            rememberRow = root.Q("chatRememberRow");
            messages = root.Q<ScrollView>("chatMessages");
            busy = root.Q<Label>("chatBusy");
            input = root.Q<TextField>("chatInput");
            keyField = root.Q<TextField>("chatKeyField");
            modelField = root.Q<TextField>("chatModelField");
            providerRow = root.Q("chatProviders");
            keyHint = root.Q<Label>("chatKeyHint");
            if (panel == null) return;

            messages.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            messages.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            keyField.isPasswordField = true;
            input.textEdition.placeholder = "Ask about anatomy, e.g. \"show me the heart valves\"";
            keyField.textEdition.placeholder = "Paste your API key";

            root.Q<Button>("chatButton").clicked += Toggle;
            root.Q<Button>("chatCloseButton").clicked += () => SetOpen(false);
            root.Q<Button>("chatSettingsButton").clicked += () => settings.ToggleInClassList("hidden");
            root.Q<Button>("chatClearButton").clicked += () =>
            {
                agent.ClearConversation();
                messages.Clear();
                AddWelcome();
            };
            root.Q<Button>("chatSaveButton").clicked += SaveSettings;
            root.Q<Button>("chatSendButton").clicked += SendCurrent;
            rememberRow.RegisterCallback<ClickEvent>(_ => SetRemember(!remember));
            input.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    SendCurrent();
                    e.StopPropagation();
                }
            }, TrickleDown.TrickleDown);

            agent.MessageAdded += AddMessage;

            if (providerRow != null) BuildProviderButtons();
            ShowProviderSettings();
            SetRemember(agent.RememberKey);
            AddWelcome();
        }

        private void OnDestroy()
        {
            if (agent != null) agent.MessageAdded -= AddMessage;
            IsOpen = false;
        }

        private void Update()
        {
            if (busy != null) busy.EnableInClassList("hidden", agent == null || !agent.Busy);
        }

        private void Toggle() => SetOpen(!IsOpen);

        private void SetOpen(bool open)
        {
            IsOpen = open;
            panel.EnableInClassList("hidden", !open);
            atlasRoot.EnableInClassList("chat-open", open);
            if (open)
            {
                atlasRoot.RemoveFromClassList("sidebar-open");
                if (string.IsNullOrEmpty(agent.ApiKey)) settings.RemoveFromClassList("hidden");
            }
        }

        private void BuildProviderButtons()
        {
            providerRow.Clear();
            foreach (AtlasAgent.Provider p in System.Enum.GetValues(typeof(AtlasAgent.Provider)))
            {
                var provider = p;
                var b = new Button(() => SelectProvider(provider)) { text = AtlasAgent.ProviderName(p) };
                b.AddToClassList("provider-button");
                b.EnableInClassList("provider-button--on", p == agent.CurrentProvider);
                b.userData = p;
                providerRow.Add(b);
            }
        }

        private void SelectProvider(AtlasAgent.Provider p)
        {
            if (p == agent.CurrentProvider || agent.Busy) return;
            // keep what was typed for the previous provider
            agent.ApiKey = keyField.value.Trim();
            agent.Model = modelField.value.Trim();
            agent.CurrentProvider = p;
            foreach (var child in providerRow.Children())
                child.EnableInClassList("provider-button--on", child.userData is AtlasAgent.Provider cp && cp == p);
            ShowProviderSettings();
            AddMessage("tool", "Using " + AtlasAgent.ProviderName(p) + ". New conversation.");
        }

        private void ShowProviderSettings()
        {
            keyField.value = agent.ApiKey;
            modelField.value = agent.Model;
            keyHint.text = AtlasAgent.KeyHint(agent.CurrentProvider);
        }

        private void SetRemember(bool value)
        {
            remember = value;
            rememberRow.EnableInClassList("remember-row--on", value);
        }

        private void SaveSettings()
        {
            agent.ApiKey = keyField.value.Trim();
            agent.Model = modelField.value.Trim();
            agent.RememberKey = remember;
            agent.SaveSettings();
            settings.AddToClassList("hidden");
            AddMessage("tool", string.IsNullOrEmpty(agent.ApiKey) ? "No API key set." : "Settings saved.");
        }

        private void SendCurrent()
        {
            string text = input.value;
            if (string.IsNullOrWhiteSpace(text) || agent.Busy) return;
            input.value = "";
            agent.Send(text.Trim());
        }

        private void AddWelcome()
        {
            AddMessage("assistant",
                "Hi! Ask me anything about the anatomy in the atlas, and I will show you the structures as I explain them. " +
                "Try: \"Show me the valves of the heart\", \"Which muscles flex the elbow?\" or \"Where is the motor cortex?\"");
        }

        private static string Escape(string text) => text.Replace("<", "\u2039").Replace(">", "\u203A");

        /// <summary>Turns the bits of Markdown models often use (**bold**, bullet lists) into UI Toolkit rich text.</summary>
        private static string FormatMarkdown(string text)
        {
            string s = Escape(text);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\*\*(.+?)\*\*", "<b>$1</b>");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(?m)^\s*[\*\-]\s+", "• ");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(?m)^#{1,6}\s*(.+)$", "<b>$1</b>");
            return s;
        }

        private void AddMessage(string role, string text)
        {
            var label = new Label(role == "assistant" ? FormatMarkdown(text) : Escape(text));
            label.enableRichText = true;
            label.AddToClassList("chat-msg");
            label.AddToClassList("chat-msg--" + role);
            label.selection.isSelectable = true;
            messages.Add(label);
            // Scroll to the newest message once it has been laid out
            messages.schedule.Execute(() => messages.scrollOffset = new Vector2(0, messages.contentContainer.layout.height)).StartingIn(30);
        }
    }
}
