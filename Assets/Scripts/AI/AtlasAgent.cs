using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace AnatomyAtlas
{
    /// <summary>
    /// AI anatomy tutor using the user's own API key (Anthropic, Google Gemini or OpenRouter), called
    /// directly from the browser.
    /// The model can act on the atlas through tools: search, show, highlight, show/hide systems,
    /// cross-section and read the atlas information for a structure.
    /// </summary>
    public class AtlasAgent : MonoBehaviour
    {
        public enum Provider { Anthropic, Gemini, OpenRouter }

        private const string AnthropicEndpoint = "https://api.anthropic.com/v1/messages";
        private const string GeminiEndpoint = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";
        private const string OpenRouterEndpoint = "https://openrouter.ai/api/v1/chat/completions";
        private const string ProviderPref = "AnatomyAtlas.Provider";
        private const int MaxSteps = 6;

        public static string DefaultModel(Provider p) => p switch
        {
            Provider.Gemini => "gemini-3.8-flash",
            Provider.OpenRouter => "openrouter/free",
            _ => "claude-haiku-5-5"
        };

        public static string ProviderName(Provider p) => p switch
        {
            Provider.Gemini => "Google Gemini (free key)",
            Provider.OpenRouter => "OpenRouter (free models)",
            _ => "Anthropic Claude"
        };

        public static string KeyHint(Provider p) => p switch
        {
            Provider.Gemini => "Free key: aistudio.google.com → Get API key",
            Provider.OpenRouter => "Key: openrouter.ai → Keys. Free models end in :free",
            _ => "Key: console.anthropic.com (paid, usage-based)"
        };

        private const string SystemPrompt =
            "You are an anatomy tutor inside an interactive 3D atlas of the human body (models from BodyParts3D, " +
            "definitions from the UBERON ontology). The user sees the 3D model next to this chat.\n" +
            "- Use the tools to SHOW what you explain: search for structures, open one with show_structure, or " +
            "highlight several with highlight_structures. Use exact names returned by search_structures.\n" +
            "- Each user message starts with an [Atlas state] line describing what the user is looking at; use it.\n" +
            "- The atlas only has the structures it contains (one adult male body, part of the muscles). If something " +
            "is not in the atlas, say so and explain it in words.\n" +
            "- Be concise and accurate (a few sentences, short lists when useful). Answer in the user's language.\n" +
            "- This is for learning anatomy; do not give personal medical advice.";

        private static readonly string ToolsJson = @"[
  { ""name"": ""search_structures"",
    ""description"": ""Find structures in the atlas by name (English anatomical terms, e.g. 'median nerve', 'mitral', 'gastrocnemius'). Returns up to 15 matches with their body system and the organ they belong to."",
    ""input_schema"": { ""type"": ""object"", ""properties"": { ""query"": { ""type"": ""string"" } }, ""required"": [""query""] } },
  { ""name"": ""show_structure"",
    ""description"": ""Open one structure in inspect mode: it comes in front of the camera and its information card is shown. Parts of organs (e.g. a heart valve) open their organ with the part selected. Takes a moment: call cross_section in a later step, not together with this."",
    ""input_schema"": { ""type"": ""object"", ""properties"": { ""name"": { ""type"": ""string"" } }, ""required"": [""name""] } },
  { ""name"": ""highlight_structures"",
    ""description"": ""Go back to the whole-body view and highlight up to 20 structures for a few seconds (makes their systems visible)."",
    ""input_schema"": { ""type"": ""object"", ""properties"": { ""names"": { ""type"": ""array"", ""items"": { ""type"": ""string"" } } }, ""required"": [""names""] } },
  { ""name"": ""set_systems"",
    ""description"": ""Show only the listed body systems. Valid names: Skeletal, Muscular, Cardiovascular, Respiratory, Nervous, Digestive, Urinary & reproductive, Endocrine & lymphoid, Sense organs, Skin."",
    ""input_schema"": { ""type"": ""object"", ""properties"": { ""visible"": { ""type"": ""array"", ""items"": { ""type"": ""string"" } } }, ""required"": [""visible""] } },
  { ""name"": ""cross_section"",
    ""description"": ""Turn the cross-section (cut through the middle, facing the user) on or off for the structure being inspected, to show its inside."",
    ""input_schema"": { ""type"": ""object"", ""properties"": { ""on"": { ""type"": ""boolean"" } }, ""required"": [""on""] } },
  { ""name"": ""get_info"",
    ""description"": ""Get the atlas information for a structure: body system, organ and definition."",
    ""input_schema"": { ""type"": ""object"", ""properties"": { ""name"": { ""type"": ""string"" } }, ""required"": [""name""] } }
]";

        private readonly Dictionary<Provider, string> keys = new Dictionary<Provider, string>();
        private readonly Dictionary<Provider, string> models = new Dictionary<Provider, string>();
        private Provider provider = Provider.Anthropic;

        public Provider CurrentProvider
        {
            get => provider;
            set
            {
                if (value == provider) return;
                provider = value;
                history.Clear(); // each provider has its own message format
            }
        }

        public string ApiKey
        {
            get => keys.TryGetValue(provider, out var k) ? k : "";
            set => keys[provider] = value ?? "";
        }

        public string Model
        {
            get => models.TryGetValue(provider, out var m) && !string.IsNullOrWhiteSpace(m) ? m : DefaultModel(provider);
            set => models[provider] = value ?? "";
        }

        public bool RememberKey { get; set; }
        public bool Busy { get; private set; }

        /// <summary>role: "user", "assistant", "tool" (an action on the atlas) or "error".</summary>
        public event Action<string, string> MessageAdded;

        private readonly JArray history = new JArray();
        private JArray tools;
        private AtlasUI ui;
        private InspectMode inspect;
        private SystemToggles systems;
        private List<SelectableStructure> all = new List<SelectableStructure>();
        private readonly Dictionary<string, SelectableStructure> byName = new Dictionary<string, SelectableStructure>();
        private readonly List<SelectableStructure> highlighted = new List<SelectableStructure>();
        private Coroutine highlightRoutine;

        public void Init(AtlasUI atlasUI, InspectMode inspectMode, SystemToggles toggles, List<SelectableStructure> structures)
        {
            ui = atlasUI;
            inspect = inspectMode;
            systems = toggles;
            all = structures ?? new List<SelectableStructure>();
            byName.Clear();
            foreach (var s in all)
                if (s != null && !byName.ContainsKey(s.DisplayName.ToLowerInvariant())) byName[s.DisplayName.ToLowerInvariant()] = s;

            foreach (Provider p in Enum.GetValues(typeof(Provider)))
            {
                keys[p] = PlayerPrefs.GetString(KeyPrefFor(p), "");
                models[p] = PlayerPrefs.GetString(ModelPrefFor(p), DefaultModel(p));
                if (keys[p].Length > 0) RememberKey = true;
            }
            provider = (Provider)Mathf.Clamp(PlayerPrefs.GetInt(ProviderPref, 0), 0, 2);
        }

        private static string KeyPrefFor(Provider p) => "AnatomyAtlas.ApiKey." + p;
        private static string ModelPrefFor(Provider p) => "AnatomyAtlas.Model." + p;

        public void SaveSettings()
        {
            foreach (Provider p in Enum.GetValues(typeof(Provider)))
            {
                string k = keys.TryGetValue(p, out var v) ? v : "";
                if (RememberKey && !string.IsNullOrEmpty(k)) PlayerPrefs.SetString(KeyPrefFor(p), k);
                else PlayerPrefs.DeleteKey(KeyPrefFor(p));
                PlayerPrefs.SetString(ModelPrefFor(p), models.TryGetValue(p, out var m) && !string.IsNullOrWhiteSpace(m) ? m.Trim() : DefaultModel(p));
            }
            PlayerPrefs.SetInt(ProviderPref, (int)provider);
            PlayerPrefs.Save();
        }

        public void ClearConversation()
        {
            if (!Busy) history.Clear();
        }

        public void Send(string text)
        {
            if (Busy || string.IsNullOrWhiteSpace(text)) return;
            if (string.IsNullOrEmpty(ApiKey))
            {
                MessageAdded?.Invoke("error", "Add your " + ProviderName(provider) + " API key in Settings first.");
                return;
            }
            MessageAdded?.Invoke("user", text);
            AppendUser(StateSummary() + "\n\n" + text);
            StartCoroutine(Run());
        }

        private sealed class ToolCall
        {
            public string Id, Name;
            public JObject Args;
        }

        private IEnumerator Run()
        {
            Busy = true;
            tools ??= JArray.Parse(ToolsJson);

            for (int step = 0; step < MaxSteps; step++)
            {
                var req = BuildRequest();
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    MessageAdded?.Invoke("error", ErrorText(req));
                    req.Dispose();
                    Rollback();
                    Busy = false;
                    yield break;
                }

                string text;
                List<ToolCall> calls;
                try
                {
                    var resp = JObject.Parse(req.downloadHandler.text);
                    ParseResponse(resp, out text, out calls);
                }
                catch (Exception e)
                {
                    MessageAdded?.Invoke("error", "Could not read the answer: " + e.Message);
                    req.Dispose();
                    Rollback();
                    Busy = false;
                    yield break;
                }
                req.Dispose();

                if (!string.IsNullOrWhiteSpace(text)) MessageAdded?.Invoke("assistant", text.Trim());
                if (calls.Count == 0) break;

                var results = new List<(ToolCall call, string result)>();
                foreach (var c in calls)
                {
                    string result;
                    try { result = ExecuteTool(c.Name, c.Args); }
                    catch (Exception e) { result = "Error: " + e.Message; }
                    string label = ToolLabel(c.Name, c.Args);
                    if (label != null) MessageAdded?.Invoke("tool", label);
                    results.Add((c, result));
                }
                AppendToolResults(results);

                yield return new WaitForSeconds(0.5f); // let the scene react (e.g. an organ flying to the camera)
            }

            Busy = false;
        }

        // ---------- provider formats ----------

        private void AppendUser(string text)
        {
            switch (provider)
            {
                case Provider.Anthropic:
                {
                    var block = new JObject { ["type"] = "text", ["text"] = text };
                    // If the conversation ended on tool results (step limit), add to that user turn
                    if (history.Count > 0 && (string)history.Last["role"] == "user") ((JArray)history.Last["content"]).Add(block);
                    else history.Add(new JObject { ["role"] = "user", ["content"] = new JArray { block } });
                    break;
                }
                case Provider.Gemini:
                {
                    var part = new JObject { ["text"] = text };
                    if (history.Count > 0 && (string)history.Last["role"] == "user") ((JArray)history.Last["parts"]).Add(part);
                    else history.Add(new JObject { ["role"] = "user", ["parts"] = new JArray { part } });
                    break;
                }
                default:
                    history.Add(new JObject { ["role"] = "user", ["content"] = text });
                    break;
            }
        }

        private UnityWebRequest BuildRequest()
        {
            string url;
            JObject body;
            switch (provider)
            {
                case Provider.Gemini:
                {
                    var decls = new JArray(tools.Select(t => new JObject
                    {
                        ["name"] = t["name"], ["description"] = t["description"], ["parameters"] = t["input_schema"]
                    }));
                    url = string.Format(GeminiEndpoint, Uri.EscapeDataString(Model.Trim()));
                    body = new JObject
                    {
                        ["systemInstruction"] = new JObject { ["parts"] = new JArray { new JObject { ["text"] = SystemPrompt } } },
                        ["contents"] = history,
                        ["tools"] = new JArray { new JObject { ["functionDeclarations"] = decls } },
                        ["generationConfig"] = new JObject { ["maxOutputTokens"] = 2048 }
                    };
                    break;
                }
                case Provider.OpenRouter:
                {
                    var fns = new JArray(tools.Select(t => new JObject
                    {
                        ["type"] = "function",
                        ["function"] = new JObject { ["name"] = t["name"], ["description"] = t["description"], ["parameters"] = t["input_schema"] }
                    }));
                    var messages = new JArray { new JObject { ["role"] = "system", ["content"] = SystemPrompt } };
                    foreach (var m in history) messages.Add(m);
                    url = OpenRouterEndpoint;
                    body = new JObject { ["model"] = Model.Trim(), ["max_tokens"] = 1024, ["messages"] = messages, ["tools"] = fns };
                    break;
                }
                default:
                    url = AnthropicEndpoint;
                    body = new JObject
                    {
                        ["model"] = Model.Trim(), ["max_tokens"] = 1024, ["system"] = SystemPrompt, ["tools"] = tools, ["messages"] = history
                    };
                    break;
            }

            var req = new UnityWebRequest(url, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Newtonsoft.Json.Formatting.None))),
                downloadHandler = new DownloadHandlerBuffer()
            };
            req.SetRequestHeader("content-type", "application/json");
            string key = ApiKey.Trim();
            switch (provider)
            {
                case Provider.Gemini:
                    req.SetRequestHeader("x-goog-api-key", key);
                    break;
                case Provider.OpenRouter:
                    req.SetRequestHeader("Authorization", "Bearer " + key);
                    req.SetRequestHeader("X-Title", "Anatomy Atlas");
                    break;
                default:
                    req.SetRequestHeader("x-api-key", key);
                    req.SetRequestHeader("anthropic-version", "2023-06-01");
                    req.SetRequestHeader("anthropic-dangerous-direct-browser-access", "true");
                    break;
            }
            return req;
        }

        private void ParseResponse(JObject resp, out string text, out List<ToolCall> calls)
        {
            calls = new List<ToolCall>();
            switch (provider)
            {
                case Provider.Gemini:
                {
                    var content = resp["candidates"]?[0]?["content"] as JObject;
                    if (content == null)
                    {
                        string reason = (string)resp["promptFeedback"]?["blockReason"] ?? (string)resp["candidates"]?[0]?["finishReason"] ?? "no answer";
                        throw new Exception("the model returned no content (" + reason + ")");
                    }
                    if (content["role"] == null) content["role"] = "model";
                    if (content["parts"] == null) content["parts"] = new JArray();
                    history.Add(content); // kept as returned (includes any thought signatures Gemini needs back)
                    var parts = (JArray)content["parts"];
                    text = string.Join("\n", parts.Where(p => p["text"] != null && (bool?)p["thought"] != true).Select(p => (string)p["text"]));
                    foreach (var p in parts.Where(p => p["functionCall"] != null))
                    {
                        var fc = p["functionCall"];
                        calls.Add(new ToolCall { Id = (string)fc["id"], Name = (string)fc["name"], Args = fc["args"] as JObject ?? new JObject() });
                    }
                    break;
                }
                case Provider.OpenRouter:
                {
                    if (resp["error"] != null) throw new Exception((string)resp["error"]?["message"] ?? "error");
                    var msg = resp["choices"]?[0]?["message"] as JObject ?? throw new Exception("no message in the answer");
                    var assistant = new JObject { ["role"] = "assistant", ["content"] = msg["content"] ?? "" };
                    if (msg["tool_calls"] is JArray tc && tc.Count > 0) assistant["tool_calls"] = tc;
                    history.Add(assistant);
                    text = (string)msg["content"] ?? "";
                    if (msg["tool_calls"] is JArray toolCalls)
                        foreach (var c in toolCalls)
                        {
                            string args = (string)c["function"]?["arguments"];
                            JObject parsed;
                            try { parsed = string.IsNullOrWhiteSpace(args) ? new JObject() : JObject.Parse(args); }
                            catch { parsed = new JObject(); }
                            calls.Add(new ToolCall { Id = (string)c["id"], Name = (string)c["function"]?["name"], Args = parsed });
                        }
                    break;
                }
                default:
                {
                    var blocks = resp["content"] as JArray ?? new JArray();
                    history.Add(new JObject { ["role"] = "assistant", ["content"] = blocks });
                    text = string.Join("\n", blocks.Where(b => (string)b["type"] == "text").Select(b => (string)b["text"]));
                    if ((string)resp["stop_reason"] == "tool_use")
                        foreach (var b in blocks.Where(b => (string)b["type"] == "tool_use"))
                            calls.Add(new ToolCall { Id = (string)b["id"], Name = (string)b["name"], Args = b["input"] as JObject ?? new JObject() });
                    break;
                }
            }
        }

        private void AppendToolResults(List<(ToolCall call, string result)> results)
        {
            switch (provider)
            {
                case Provider.Gemini:
                {
                    var parts = new JArray();
                    foreach (var (call, result) in results)
                    {
                        var fr = new JObject { ["name"] = call.Name, ["response"] = new JObject { ["result"] = result } };
                        if (!string.IsNullOrEmpty(call.Id)) fr["id"] = call.Id;
                        parts.Add(new JObject { ["functionResponse"] = fr });
                    }
                    history.Add(new JObject { ["role"] = "user", ["parts"] = parts });
                    break;
                }
                case Provider.OpenRouter:
                    foreach (var (call, result) in results)
                        history.Add(new JObject { ["role"] = "tool", ["tool_call_id"] = call.Id, ["content"] = result });
                    break;
                default:
                {
                    var content = new JArray();
                    foreach (var (call, result) in results)
                        content.Add(new JObject { ["type"] = "tool_result", ["tool_use_id"] = call.Id, ["content"] = result });
                    history.Add(new JObject { ["role"] = "user", ["content"] = content });
                    break;
                }
            }
        }

        /// <summary>True for a finished assistant turn (no tool calls waiting for results).</summary>
        private bool IsCompleteAssistantTurn(JObject m)
        {
            switch (provider)
            {
                case Provider.Gemini:
                    return (string)m["role"] == "model" && !((JArray)m["parts"] ?? new JArray()).Any(p => p["functionCall"] != null);
                case Provider.OpenRouter:
                    return (string)m["role"] == "assistant" && m["tool_calls"] == null;
                default:
                    return (string)m["role"] == "assistant" && !((JArray)m["content"] ?? new JArray()).Any(b => (string)b["type"] == "tool_use");
            }
        }

        /// <summary>After an error, drop the unanswered turn so the conversation stays valid.</summary>
        private void Rollback()
        {
            while (history.Count > 0 && !IsCompleteAssistantTurn((JObject)history.Last))
                history.RemoveAt(history.Count - 1);
        }

        private static string ErrorText(UnityWebRequest req)
        {
            if (req.responseCode == 401 || req.responseCode == 403) return "The API key was rejected. Check it in Settings.";
            if (req.responseCode == 429) return "Rate limit or credit limit reached. Try again later.";
            string msg = req.error;
            try
            {
                var j = JObject.Parse(req.downloadHandler?.text ?? "");
                msg = (string)j["error"]?["message"] ?? msg;
            }
            catch { /* not JSON */ }
            return "Request failed (" + req.responseCode + "): " + msg;
        }

        private string StateSummary()
        {
            var sb = new StringBuilder("[Atlas state] ");
            if (inspect != null && inspect.IsInspecting)
            {
                var c = inspect.Current;
                sb.Append("Inspecting: ").Append(c.DisplayName).Append(" (").Append(c.BodySystem).Append(" system).");
                if (inspect.SelectedPart != null) sb.Append(" Selected part: ").Append(inspect.SelectedPart.DisplayName).Append('.');
                if (inspect.SectionActive) sb.Append(" Cross-section on.");
            }
            else sb.Append("Viewing the whole body.");
            if (systems != null)
                sb.Append(" Visible systems: ").Append(string.Join(", ", systems.Entries.Where(e => e.visible).Select(e => e.name))).Append('.');
            return sb.ToString();
        }

        // ---------- tools ----------

        private string ExecuteTool(string name, JObject input)
        {
            switch (name)
            {
                case "search_structures":
                {
                    var matches = Search((string)input["query"] ?? "", 15);
                    if (matches.Count == 0) return "No matches. Try a different or more general term.";
                    return string.Join("\n", matches.Select(s => s.DisplayName + " | " + s.BodySystem +
                                                                 (string.IsNullOrEmpty(s.PartOf) ? "" : " | part of " + s.PartOf)));
                }
                case "show_structure":
                {
                    var s = Resolve((string)input["name"]);
                    if (s == null) return "Not found in the atlas. Use search_structures first.";
                    ui.Focus(s);
                    return "Now showing " + s.DisplayName + ".";
                }
                case "highlight_structures":
                {
                    var found = new List<SelectableStructure>();
                    var missing = new List<string>();
                    foreach (var n in (input["names"] as JArray ?? new JArray()).Select(v => (string)v).Take(20))
                    {
                        var s = Resolve(n);
                        if (s != null) found.Add(s); else missing.Add(n);
                    }
                    if (inspect.IsInspecting) inspect.End();
                    foreach (var s in found) systems?.SetVisible(s.BodySystem, true);
                    ui.RefreshSystems();
                    Highlight(found);
                    return "Highlighted: " + string.Join(", ", found.Select(s => s.DisplayName)) +
                           (missing.Count > 0 ? ". Not found: " + string.Join(", ", missing) : "");
                }
                case "set_systems":
                {
                    if (systems == null) return "Body systems are not available in this scene.";
                    var wanted = (input["visible"] as JArray ?? new JArray()).Select(v => ((string)v).ToLowerInvariant()).ToList();
                    foreach (var e in systems.Entries)
                        systems.SetVisible(e.name, wanted.Any(w => e.name.ToLowerInvariant().StartsWith(w) || w.StartsWith(e.name.ToLowerInvariant())));
                    ui.RefreshSystems();
                    return "Visible systems: " + string.Join(", ", systems.Entries.Where(e => e.visible).Select(e => e.name));
                }
                case "cross_section":
                {
                    if (!inspect.IsInspecting) return "Nothing is being inspected. Use show_structure first.";
                    bool on = input["on"] != null && (bool)input["on"];
                    if (inspect.SectionActive != on) inspect.ToggleSection();
                    return "Cross-section " + (on ? "on" : "off") + ".";
                }
                case "get_info":
                {
                    var s = Resolve((string)input["name"]);
                    if (s == null) return "Not found in the atlas.";
                    return s.DisplayName + "\nSystem: " + s.BodySystem +
                           (string.IsNullOrEmpty(s.PartOf) ? "" : "\nPart of: " + s.PartOf) + "\n" + s.Description;
                }
                default:
                    return "Unknown tool.";
            }
        }

        private static string ToolLabel(string name, JObject input)
        {
            switch (name)
            {
                case "search_structures": return "Searching the atlas: " + (string)input["query"];
                case "show_structure": return "Showing: " + (string)input["name"];
                case "highlight_structures": return "Highlighting " + ((input["names"] as JArray)?.Count ?? 0) + " structures";
                case "set_systems": return "Changing visible systems";
                case "cross_section": return "Cross-section " + ((input["on"] != null && (bool)input["on"]) ? "on" : "off");
                default: return null;
            }
        }

        private List<SelectableStructure> Search(string query, int max)
        {
            var terms = query.ToLowerInvariant().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (terms.Length == 0) return new List<SelectableStructure>();
            return all.Where(s => s != null && terms.All(t => s.DisplayName.ToLowerInvariant().Contains(t)))
                      .OrderBy(s => s.DisplayName.Length)
                      .Take(max)
                      .ToList();
        }

        private SelectableStructure Resolve(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            if (byName.TryGetValue(name.Trim().ToLowerInvariant(), out var s)) return s;
            return Search(name, 1).FirstOrDefault();
        }

        private void Highlight(List<SelectableStructure> list)
        {
            foreach (var s in highlighted) if (s != null) s.SetHighlighted(false);
            highlighted.Clear();
            highlighted.AddRange(list);
            foreach (var s in highlighted) s.SetHighlighted(true);
            if (highlightRoutine != null) StopCoroutine(highlightRoutine);
            highlightRoutine = StartCoroutine(ClearHighlightLater(8f));
        }

        private IEnumerator ClearHighlightLater(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            foreach (var s in highlighted) if (s != null) s.SetHighlighted(false);
            highlighted.Clear();
        }
    }
}
