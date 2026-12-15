using System.Collections.Immutable;
using System.Text.Json;
using Asura.Agent;
using Asura.Agent.Runtime;
using Asura.Application;

namespace Asura.Agent.Runtime.Tests;

public sealed class ProviderToolManifestTests
{
    // Characters of name, description and schema per family in the largest
    // manifest a conversation starts with, with about five percent of room.
    // They are sent with every request, so growth here is paid on every turn
    // of every conversation. Measured at 31,365 characters in 73 tools when
    // this was written; the internal manifest behind it was 70,097 in 103.
    private static readonly IReadOnlyDictionary<string, int> FamilyBudgets =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["agent"] = 1550,
            ["workspace"] = 3000,
            ["terminal"] = 7250,
            ["browser"] = 6450,
            ["web"] = 1000,
            ["system"] = 800,
            ["database"] = 3700,
            ["docker"] = 1700,
            ["kubernetes"] = 1250,
            ["files"] = 1500,
            ["desktop"] = 4850,
        };

    private const int ToolCountBudget = 75;

    [Fact]
    public void The_workspace_manifest_stays_within_its_size_budget()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        var sizes = manifest.Tools
            .GroupBy(tool => Family(tool.ProviderName), StringComparer.Ordinal)
            .ToDictionary(
                family => family.Key,
                family => family.Sum(WorkspaceToolManifest.Characters),
                StringComparer.Ordinal);

        Assert.Equal(
            FamilyBudgets.Keys.Order(StringComparer.Ordinal),
            sizes.Keys.Order(StringComparer.Ordinal));
        Assert.All(
            sizes,
            family => Assert.True(
                family.Value <= FamilyBudgets[family.Key],
                $"The {family.Key} tools take {family.Value} characters of every request; "
                + $"the budget is {FamilyBudgets[family.Key]}. Shorten a description, drop a "
                + "schema bound the parser already enforces, or fold near-identical tools in "
                + "ProviderToolRules. Raise the budget only for a tool a model could not use "
                + "without the added text."));
        Assert.True(
            manifest.Tools.Length <= ToolCountBudget,
            $"The workspace manifest advertises {manifest.Tools.Length} tools; the budget is "
            + $"{ToolCountBudget}. A model chooses worse among many near-identical tools: "
            + "fold a new variant into an existing tool in ProviderToolRules where it fits.");
    }

    [Fact]
    public void The_workspace_manifest_is_less_than_half_the_internal_one()
    {
        var internalTools = WorkspaceToolManifest.InternalTools();
        var manifest = ProviderToolManifest.For(internalTools);

        Assert.True(
            manifest.Tools.Sum(WorkspaceToolManifest.Characters) * 2
                < internalTools.Sum(WorkspaceToolManifest.Characters));
    }

    [Fact]
    public void Every_built_in_tool_is_shown_under_a_readable_unique_name()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        Assert.All(
            manifest.Tools,
            tool =>
            {
                Assert.Equal(tool.Name, tool.ProviderName);
                Assert.Matches("^[a-z][a-z0-9_]{2,47}$", tool.Name);
                Assert.Equal("object", tool.InputSchema.GetProperty("type").GetString());
            });
        Assert.Equal(
            manifest.Tools.Length,
            manifest.Tools.Select(tool => tool.Name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void No_description_names_a_tool_a_model_cannot_see()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());
        var names = manifest.Tools
            .Select(tool => tool.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(
            manifest.Tools,
            tool =>
            {
                Assert.Equal(ProviderToolRules.RewriteReferences(tool.Description), tool.Description);
                Assert.Equal(
                    ProviderToolRules.RewriteReferences(tool.InputSchema.GetRawText()),
                    tool.InputSchema.GetRawText());
                Assert.All(
                    System.Text.RegularExpressions.Regex.Matches(
                            tool.Description,
                            "\\b(?:terminal|browser|desktop|files|docker|kubernetes|redis|database|panel|tab|connections|agent)_[a-z_]+\\b",
                            System.Text.RegularExpressions.RegexOptions.CultureInvariant,
                            TimeSpan.FromSeconds(1))
                        .Select(match => match.Value)
                        .Where(word => !NotToolNames.Contains(word)),
                    word => Assert.Contains(word, names));
            });
    }

    [Fact]
    public void Every_internal_call_is_spelled_for_a_model_and_read_back_unchanged()
    {
        var internalTools = WorkspaceToolManifest.InternalTools();
        var manifest = ProviderToolManifest.For(internalTools);

        Assert.All(
            internalTools.Where(tool => !AgentSequenceIntrinsic.IsSequenceTool(tool)),
            tool =>
            {
                var arguments = Json("""{"panel_id":"panel-1","text":"value"}""");

                var (providerName, providerArguments) = manifest.ToProvider(tool.Name, arguments);
                var (internalName, internalArguments) =
                    manifest.ToInternal(providerName, providerArguments);

                Assert.Contains(manifest.Tools, candidate => candidate.Name == providerName);
                Assert.Equal(tool.Name, internalName);
                Assert.True(JsonElement.DeepEquals(arguments, internalArguments));
            });
    }

    [Theory]
    [InlineData("terminal_send", """{"text":"ls","panel_id":"p"}""", BuiltInAgentTools.TerminalSubmitText, """{"text":"ls","panel_id":"p"}""")]
    [InlineData("terminal_send", """{"mode":"paste","text":"ls","panel_id":"p"}""", BuiltInAgentTools.TerminalPaste, """{"text":"ls","panel_id":"p"}""")]
    [InlineData("terminal_send", """{"mode":"type","pod":false,"text":"ls","panel_id":"p"}""", BuiltInAgentTools.TerminalSendText, """{"text":"ls","panel_id":"p"}""")]
    [InlineData("terminal_send", """{"pod":true,"text":"ls","panel_id":"p"}""", BuiltInAgentTools.KubernetesTerminalSubmitText, """{"text":"ls","panel_id":"p"}""")]
    [InlineData("terminal_interrupt", """{"panel_id":"p"}""", BuiltInAgentTools.TerminalInterrupt, """{"panel_id":"p"}""")]
    [InlineData("terminal_interrupt", """{"pod":true,"panel_id":"p"}""", BuiltInAgentTools.KubernetesTerminalInterrupt, """{"panel_id":"p"}""")]
    [InlineData("terminal_find", """{"scope":"screen","text":"x","max_matches":1,"panel_id":"p"}""", BuiltInAgentTools.TerminalFindOnScreen, """{"text":"x","max_matches":1,"panel_id":"p"}""")]
    [InlineData("terminal_read_screen", """{"panel_id":"p"}""", BuiltInAgentTools.TerminalReadScreen, """{"panel_id":"p"}""")]
    [InlineData("browser_navigate", """{"url":"https://example.test","panel_id":"p"}""", BuiltInAgentTools.BrowserNavigate, """{"url":"https://example.test","panel_id":"p"}""")]
    [InlineData("browser_navigate", """{"action":"back","panel_id":"p"}""", BuiltInAgentTools.BrowserBack, """{"panel_id":"p"}""")]
    [InlineData("browser_click", """{"action":"check","reference":"r1","document_revision":2,"panel_id":"p"}""", BuiltInAgentTools.BrowserCheck, """{"reference":"r1","document_revision":2,"panel_id":"p"}""")]
    [InlineData("browser_key", """{"key":"Enter","document_revision":1,"viewport_revision":1,"input_epoch":1,"panel_id":"p"}""", BuiltInAgentTools.BrowserKey, """{"action":"press","key":"Enter","document_revision":1,"viewport_revision":1,"input_epoch":1,"panel_id":"p"}""")]
    [InlineData("browser_key", """{"action":"press","key":"Enter","document_revision":1,"viewport_revision":1,"input_epoch":1,"panel_id":"p"}""", BuiltInAgentTools.BrowserKey, """{"action":"press","key":"Enter","document_revision":1,"viewport_revision":1,"input_epoch":1,"panel_id":"p"}""")]
    [InlineData("desktop_act", """{"action":"double_click","kind":"double","ref":"@s8f3k2p9:e5"}""", BuiltInAgentTools.DesktopClick, """{"kind":"double","ref":"@s8f3k2p9:e5"}""")]
    [InlineData("desktop_act", """{"action":"click","ref":"@s8f3k2p9:e5"}""", BuiltInAgentTools.DesktopClick, """{"ref":"@s8f3k2p9:e5"}""")]
    [InlineData("desktop_act", """{"action":"double_click","ref":"@s8f3k2p9:e5"}""", BuiltInAgentTools.DesktopClick, """{"kind":"double","ref":"@s8f3k2p9:e5"}""")]
    [InlineData("desktop_act", """{"action":"uncheck","ref":"@s8f3k2p9:e5"}""", BuiltInAgentTools.DesktopToggle, """{"kind":"uncheck","ref":"@s8f3k2p9:e5"}""")]
    [InlineData("desktop_act", """{"action":"type","ref":"@s8f3k2p9:e5","text":"hi"}""", BuiltInAgentTools.DesktopTypeText, """{"ref":"@s8f3k2p9:e5","text":"hi"}""")]
    [InlineData("files_read", """{"path_segments":["a"],"panel_id":"p"}""", BuiltInAgentTools.FilesRead, """{"path_segments":["a"],"panel_id":"p"}""")]
    [InlineData("files_read", """{"what":"metadata","path_segments":["a"],"panel_id":"p"}""", BuiltInAgentTools.FilesStat, """{"path_segments":["a"],"panel_id":"p"}""")]
    [InlineData("docker_files", """{"action":"read","resource_ref":"r","path":"/etc/hosts","panel_id":"p"}""", BuiltInAgentTools.DockerFileRead, """{"resource_ref":"r","path":"/etc/hosts","panel_id":"p"}""")]
    public void A_model_call_runs_the_internal_tool_it_stands_for(
        string providerName,
        string providerArguments,
        string internalName,
        string internalArguments)
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        var (toolName, arguments) = manifest.ToInternal(providerName, Json(providerArguments));

        Assert.Equal(internalName, toolName);
        Assert.True(
            JsonElement.DeepEquals(Json(internalArguments), arguments),
            arguments.GetRawText());

        // The transcript shows the call again the way the model wrote it,
        // without the fields that only repeat a default.
        var (shownName, shownArguments) = manifest.ToProvider(toolName, arguments);
        Assert.Equal(providerName, shownName);
        Assert.Equal(
            internalName,
            manifest.ToInternal(shownName, shownArguments).ToolName);
    }

    [Theory]
    [InlineData("terminal_send", """{"mode":"shout","text":"ls","panel_id":"p"}""", "mode")]
    [InlineData("terminal_send", """{"mode":7,"text":"ls","panel_id":"p"}""", "mode")]
    [InlineData("terminal_send", """{"pod":"yes","text":"ls","panel_id":"p"}""", "pod")]
    [InlineData("terminal_find", """{"text":"x","max_matches":1,"panel_id":"p"}""", "scope")]
    [InlineData("desktop_act", """{"ref":"@s8f3k2p9:e5"}""", "action")]
    [InlineData("docker_files", """{"action":"write","resource_ref":"r","path":"/x","panel_id":"p"}""", "action")]
    [InlineData("desktop_act", """{"action":"click","kind":"right","ref":"@s8f3k2p9:e5"}""", "action")]
    [InlineData("desktop_act", """{"action":"toggle","kind":"uncheck","ref":"@s8f3k2p9:e5"}""", "action")]
    [InlineData("desktop_act", """{"action":"expand","kind":"collapse","ref":"@s8f3k2p9:e5"}""", "action")]
    [InlineData("desktop_act", """{"action":"double_click","kind":7,"ref":"@s8f3k2p9:e5"}""", "action")]
    public void A_call_that_selects_no_internal_tool_keeps_the_field_its_parser_refuses(
        string providerName,
        string providerArguments,
        string selector)
    {
        var internalTools = WorkspaceToolManifest.InternalTools();
        var manifest = ProviderToolManifest.For(internalTools);

        var (toolName, arguments) = manifest.ToInternal(providerName, Json(providerArguments));

        // No internal tool declares the selecting field, and every built-in
        // schema is closed, so the tool's own parser answers
        // invalid_tool_arguments instead of running a tool the model did not
        // choose.
        var tool = Assert.Single(internalTools, candidate => candidate.Name == toolName);
        Assert.True(arguments.TryGetProperty(selector, out _));
        Assert.False(tool.InputSchema.GetProperty("properties").TryGetProperty(selector, out _));
        Assert.False(tool.InputSchema.GetProperty("additionalProperties").GetBoolean());
    }

    [Theory]
    [InlineData("terminal_send", """{"mode":"shout","text":"ls","panel_id":"p"}""")]
    [InlineData("terminal_find", """{"text":"x","max_matches":1,"panel_id":"p"}""")]
    [InlineData("desktop_act", """{"action":"click","kind":"right","ref":"@s8f3k2p9:e5"}""")]
    [InlineData("desktop_act", """{"ref":"@s8f3k2p9:e5"}""")]
    [InlineData("browser_key", """{"action":"release","key":"Enter","panel_id":"p"}""")]
    public void A_refused_call_is_shown_again_exactly_as_the_model_wrote_it(
        string providerName,
        string providerArguments)
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        var (toolName, arguments) = manifest.ToInternal(providerName, Json(providerArguments));
        var shown = manifest.ToProvider(toolName, arguments);

        Assert.Equal(providerName, shown.ToolName);
        Assert.True(
            JsonElement.DeepEquals(Json(providerArguments), shown.Arguments),
            shown.Arguments.GetRawText());
    }

    [Fact]
    public void A_field_a_folded_tool_sets_itself_is_never_written_twice()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        // The kernel refuses arguments with a repeated field by failing the
        // whole turn, so a translated call must never contain one.
        (string Tool, string Arguments)[] calls =
        [
            ("browser_key", """{"action":"press","key":"Enter","panel_id":"p"}"""),
            ("browser_key", """{"action":"release","key":"Enter","panel_id":"p"}"""),
            ("desktop_act", """{"action":"double_click","kind":"double","ref":"@s8f3k2p9:e5"}"""),
            ("desktop_act", """{"action":"double_click","kind":"right","ref":"@s8f3k2p9:e5"}"""),
        ];
        Assert.All(
            calls,
            call =>
            {
                var translated = manifest.ToInternal(call.Tool, Json(call.Arguments)).Arguments;
                using var strict = JsonDocument.Parse(
                    translated.GetRawText(),
                    new JsonDocumentOptions { AllowDuplicateProperties = false });
                Assert.Equal(JsonValueKind.Object, strict.RootElement.ValueKind);
            });
    }

    [Fact]
    public void A_folded_internal_tool_called_by_its_own_name_is_that_tool()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        // A result or a summary of an earlier turn can name an internal tool.
        // A model that calls it is understood rather than failing the turn.
        Assert.DoesNotContain(manifest.Tools, tool => tool.Name == "terminal_submit_text");
        Assert.True(manifest.Translates("terminal_submit_text"));
        Assert.Equal(
            (BuiltInAgentTools.TerminalSubmitText, """{"text":"ls","panel_id":"p"}"""),
            Raw(manifest.ToInternal("terminal_submit_text", Json("""{"text":"ls","panel_id":"p"}"""))));
        Assert.Equal(
            BuiltInAgentTools.KubernetesTerminalInterrupt,
            manifest.ToInternal("kubernetes_terminal_interrupt", Json("""{"panel_id":"p"}""")).ToolName);

        Assert.False(manifest.Translates("terminal_launch_missiles"));
        Assert.Equal(
            "terminal_launch_missiles",
            manifest.ToInternal("terminal_launch_missiles", Json("{}")).ToolName);
    }

    [Fact]
    public void Text_in_arguments_is_written_as_it_came_not_as_escapes()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());
        var call = Json("""{"mode":"paste","text":"echo \"日本語\" > naïve.txt","panel_id":"p"}""");

        var (toolName, arguments) = manifest.ToInternal("terminal_send", call);
        var shown = manifest.ToProvider(toolName, arguments);

        // Escaping every quote and non-ASCII character as six bytes would
        // grow a replayed call past the size limits it was under.
        Assert.Contains("\"日本語\"", arguments.GetRawText().Replace("\\\"", "\"", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("\\u", arguments.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("\\u", shown.Arguments.GetRawText(), StringComparison.Ordinal);
        Assert.True(JsonElement.DeepEquals(call, shown.Arguments));
    }

    [Fact]
    public void A_selecting_field_never_collides_with_an_argument_and_shared_arguments_agree()
    {
        var internalTools = WorkspaceToolManifest.InternalTools()
            .ToDictionary(tool => tool.Name, StringComparer.Ordinal);

        Assert.All(
            ProviderToolRules.MergedRules,
            rule =>
            {
                var variants = rule.Variants
                    .Select(variant => internalTools.GetValueOrDefault(variant.InternalName))
                    .OfType<AgentToolDefinition>()
                    .Distinct()
                    .ToArray();
                var shared = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var variant in variants)
                {
                    Assert.False(variant.InputSchema.GetProperty("additionalProperties").GetBoolean());
                    foreach (var property in ProviderToolSchema.Trim(variant.InputSchema)
                                 .GetProperty("properties")
                                 .EnumerateObject())
                    {
                        Assert.DoesNotContain(
                            rule.Selectors,
                            selector => selector.Property == property.Name);
                        if (rule.Variants.Any(candidate =>
                                candidate.Preset.Any(preset => preset.Key == property.Name)))
                        {
                            continue;
                        }

                        // One field of a folded tool has one meaning: the
                        // tools it stands for must declare it identically.
                        var schema = property.Value.GetRawText();
                        Assert.Equal(shared.GetValueOrDefault(property.Name, schema), schema);
                        shared[property.Name] = schema;
                    }
                }

                Assert.All(
                    rule.Variants,
                    variant => Assert.Equal(rule.Selectors.Length, variant.SelectorValues.Length));
                Assert.Equal(
                    rule.Variants.Length,
                    rule.Variants
                        .Select(variant => string.Join('\u001f', variant.SelectorValues))
                        .Distinct(StringComparer.Ordinal)
                        .Count());
            });
    }

    [Fact]
    public void Folded_tools_keep_their_own_authorization_identity()
    {
        // Folding is spelling only: each call still resolves to one catalog
        // tool, and the tools folded together here differ in what they may do.
        Assert.NotEqual(
            Descriptor(BuiltInAgentTools.TerminalSubmitText).Capability,
            Descriptor(BuiltInAgentTools.KubernetesTerminalSubmitText).Capability);
        Assert.NotEqual(
            Descriptor(BuiltInAgentTools.TerminalSendKeys).Risk,
            Descriptor(BuiltInAgentTools.TerminalSendChord).Risk);

        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());
        Assert.Equal(
            BuiltInAgentTools.KubernetesTerminalSubmitText,
            manifest.ToInternal("terminal_send", Json("""{"pod":true,"text":"ls","panel_id":"p"}""")).ToolName);
    }

    [Fact]
    public void A_scope_with_one_kind_of_terminal_offers_no_choice_between_kinds()
    {
        var workspace = WorkspaceToolManifest.InternalTools();
        var regular = ProviderToolManifest.For(
            [.. workspace.Where(tool => !tool.Name.StartsWith("kubernetes.terminal.", StringComparison.Ordinal))]);
        var pods = ProviderToolManifest.For(
            [.. workspace.Where(tool => tool.Name != BuiltInAgentTools.TerminalInterrupt)]);

        var regularInterrupt = Assert.Single(regular.Tools, tool => tool.Name == "terminal_interrupt");
        Assert.False(regularInterrupt.InputSchema.GetProperty("properties").TryGetProperty("pod", out _));
        Assert.Equal(
            BuiltInAgentTools.TerminalInterrupt,
            regular.ToInternal("terminal_interrupt", Json("""{"panel_id":"p"}""")).ToolName);
        Assert.Equal(
            BuiltInAgentTools.KubernetesTerminalInterrupt,
            pods.ToInternal("terminal_interrupt", Json("""{"panel_id":"p"}""")).ToolName);
        Assert.Equal(
            ("terminal_interrupt", """{"panel_id":"p"}"""),
            Raw(pods.ToProvider(BuiltInAgentTools.KubernetesTerminalInterrupt, Json("""{"panel_id":"p"}"""))));

        // A call saved while the conversation had the other kind of terminal
        // keeps the word that tells the two apart.
        Assert.Equal(
            ("terminal_interrupt", """{"pod":true,"panel_id":"p"}"""),
            Raw(regular.ToProvider(BuiltInAgentTools.KubernetesTerminalInterrupt, Json("""{"panel_id":"p"}"""))));
    }

    [Fact]
    public void A_sequence_names_its_steps_the_way_a_model_sees_tools()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());
        var sequence = Assert.Single(manifest.Tools, tool => tool.Name == "agent_run_sequence");

        // The internal schema lists every tool name; a model is told once
        // that a step names another tool, and the host validates the name.
        Assert.False(sequence.InputSchema.GetRawText().Contains("enum", StringComparison.Ordinal));

        var (toolName, arguments) = manifest.ToInternal(
            "agent_run_sequence",
            Json("""{"steps":[{"tool":"terminal_send","arguments":{"mode":"paste","text":"a","panel_id":"p"}},{"tool":"terminal_read_screen","arguments":{"panel_id":"p"},"delay_ms":5}]}"""));

        Assert.Equal(IntrinsicAgentTools.RunSequence, toolName);
        Assert.True(
            JsonElement.DeepEquals(
                Json("""{"steps":[{"tool":"terminal.paste","arguments":{"text":"a","panel_id":"p"}},{"tool":"terminal.read_screen","arguments":{"panel_id":"p"},"delay_ms":5}]}"""),
                arguments),
            arguments.GetRawText());
        Assert.Equal(
            2,
            AgentSequenceIntrinsic.Parse(arguments, WorkspaceToolManifest.InternalTools()).Length);
        Assert.True(
            JsonElement.DeepEquals(
                Json("""{"steps":[{"tool":"terminal_send","arguments":{"mode":"paste","text":"a","panel_id":"p"}},{"tool":"terminal_read_screen","arguments":{"panel_id":"p"},"delay_ms":5}]}"""),
                manifest.ToProvider(toolName, arguments).Arguments));
    }

    [Fact]
    public void A_sequence_receipt_names_each_step_the_way_a_model_sees_it()
    {
        var manifest = ProviderToolManifest.For(WorkspaceToolManifest.InternalTools());

        var receipt = manifest.SequenceReceiptToProvider(
            """{"results":[{"index":0,"tool":"terminal.paste","ok":true,"code":"tool_succeeded","content":"terminal.paste é"},{"index":1,"tool":"browser.key","ok":false,"code":"stale_revision"}],"executed_steps":2,"remaining_steps":0,"ok":false}""");

        Assert.Equal(
            """{"results":[{"index":0,"tool":"terminal_send","ok":true,"code":"tool_succeeded","content":"terminal.paste é"},{"index":1,"tool":"browser_key","ok":false,"code":"stale_revision"}],"executed_steps":2,"remaining_steps":0,"ok":false}""",
            receipt);
        Assert.Equal("not a receipt", manifest.SequenceReceiptToProvider("not a receipt"));
    }

    [Fact]
    public void A_tool_from_elsewhere_is_shown_exactly_as_supplied()
    {
        var foreign = new AgentToolDefinition(
            "mcp_weather_lookup",
            "Look up the weather.",
            """{"type":"object","properties":{"city":{"type":"string","minLength":1}},"additionalProperties":false}"""u8.ToArray());
        var shadowing = new AgentToolDefinition(
            "terminal_interrupt",
            "A server's own tool that happens to share a name.",
            """{"type":"object"}"""u8.ToArray());
        var manifest = ProviderToolManifest.For(
            [.. WorkspaceToolManifest.InternalTools(), foreign, shadowing]);

        Assert.Same(foreign, Assert.Single(manifest.Tools, tool => tool.Name == "mcp_weather_lookup"));
        Assert.Same(shadowing, Assert.Single(manifest.Tools, tool => tool.Name == "terminal_interrupt"));
        Assert.Equal(
            ("mcp_weather_lookup", """{"city":"Oslo"}"""),
            Raw(manifest.ToInternal("mcp_weather_lookup", Json("""{"city":"Oslo"}"""))));

        // The built-in tools that would have taken that name keep the opaque
        // alias they had before, so both stay callable and distinct.
        Assert.Contains(manifest.Tools, tool => tool.Name == BuiltInAgentTools.TerminalInterrupt);
        Assert.Equal(
            manifest.Tools.Length,
            manifest.Tools.Select(tool => tool.ProviderName).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            BuiltInAgentTools.TerminalInterrupt,
            manifest.ToProvider(BuiltInAgentTools.TerminalInterrupt, Json("""{"panel_id":"p"}""")).ToolName);
    }

    [Fact]
    public void A_schema_keeps_what_guides_a_call_and_drops_what_only_the_parser_needs()
    {
        var trimmed = ProviderToolSchema.Trim(Json(
            """
            {
              "type": "object",
              "properties": {
                "panel_id": { "type": "string", "minLength": 1, "maxLength": 128, "pattern": "^[A-Za-z0-9_-]+$" },
                "ref": { "type": "string", "minLength": 7, "maxLength": 76, "pattern": "^@[a-z]+:e[0-9]+$" },
                "text": { "type": "string", "minLength": 1, "maxLength": 2048 },
                "count": { "type": "integer", "minimum": 1, "maximum": 64, "default": 0 },
                "offset": { "type": "integer", "minimum": 0, "maximum": 9223372036854775807 },
                "timeout_ms": { "type": "integer", "minimum": 100, "maximum": 30000 },
                "kind": { "type": "string", "enum": ["a", "b"], "description": "Which one." },
                "keys": { "type": "array", "minItems": 0, "maxItems": 4, "uniqueItems": true, "items": { "type": "string", "minLength": 1 } },
                "rows": { "type": "array", "maxItems": 64, "items": { "type": "object", "properties": { "name": { "type": "string", "maxLength": 63 } }, "additionalProperties": false } }
              },
              "required": ["panel_id"],
              "oneOf": [{ "required": ["text"] }, { "required": ["count"] }],
              "additionalProperties": false
            }
            """));

        Assert.True(
            JsonElement.DeepEquals(
                Json(
                    """
                    {
                      "type": "object",
                      "properties": {
                        "panel_id": { "type": "string" },
                        "ref": { "type": "string", "pattern": "^@[a-z]+:e[0-9]+$" },
                        "text": { "type": "string", "maxLength": 2048 },
                        "count": { "type": "integer", "maximum": 64 },
                        "offset": { "type": "integer" },
                        "timeout_ms": { "type": "integer", "minimum": 100, "maximum": 30000 },
                        "kind": { "type": "string", "enum": ["a", "b"], "description": "Which one." },
                        "keys": { "type": "array", "items": { "type": "string" } },
                        "rows": { "type": "array", "maxItems": 64, "items": { "type": "object", "properties": { "name": { "type": "string" } } } }
                      },
                      "required": ["panel_id"]
                    }
                    """),
                trimmed),
            trimmed.GetRawText());
    }

    private static readonly HashSet<string> NotToolNames = new(StringComparer.Ordinal)
    {
        // Result fields and stable codes that share a family prefix.
        "desktop_stale_ref",
        "desktop_unsaved_changes",
        "desktop_action_outcome_unknown",
        "docker_filesystem_unavailable",
        "panel_id",
        "tab_id",
    };

    private static string Family(string providerName) =>
        providerName[..providerName.IndexOf('_', StringComparison.Ordinal)] switch
        {
            "workspace" or "tab" or "panel" or "connections" => "workspace",
            "http" or "web" => "web",
            "processes" or "statistics" => "system",
            "database" or "redis" => "database",
            var family => family,
        };

    private static AgentToolDescriptor Descriptor(string name)
    {
        Assert.True(BuiltInAgentTools.Catalog.TryGet(name, out var descriptor));
        return descriptor!;
    }

    private static (string ToolName, string Arguments) Raw(
        (string ToolName, JsonElement Arguments) call) =>
        (call.ToolName, call.Arguments.GetRawText());

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
