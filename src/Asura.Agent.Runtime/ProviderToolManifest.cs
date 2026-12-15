using System.Buffers;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using Asura.Agent;
using Asura.Application;

namespace Asura.Agent.Runtime;

/// <summary>
/// The tools one run advertises, as a model reads them: readable names, the
/// near-identical tools folded into one, and schemas trimmed to what guides a
/// call. It translates a model's call back to the internal tool it stands for,
/// and an internal call in the transcript to the call the model would have
/// written, so everything behind the provider keeps using internal names.
/// </summary>
internal sealed class ProviderToolManifest
{
    private static readonly ConditionalWeakTable<AgentToolDefinition[], ProviderToolManifest> Cache = [];
    private static readonly ConditionalWeakTable<AgentToolDefinition[], AgentToolDefinition[]> Sources = [];

    // Arguments are written the way the provider adapters write them. The
    // default encoder would turn every quote and non-ASCII character into a
    // six-byte escape, growing a replayed call past the limits it was under.
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Dictionary<string, Entry> _entriesByProviderName;
    private readonly Dictionary<string, string> _internalByOwnName;

    private ProviderToolManifest(ImmutableArray<AgentToolDefinition> internalTools)
    {
        _entriesByProviderName = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var tools = ImmutableArray.CreateBuilder<AgentToolDefinition>(internalTools.Length);
        var presentByRule = new Dictionary<string, List<AgentToolDefinition>>(StringComparer.Ordinal);
        var order = new List<(ProviderToolRule? Rule, AgentToolDefinition Tool)>();
        foreach (var tool in internalTools)
        {
            if (!ProviderToolRules.IsBuiltIn(tool.Name))
            {
                order.Add((null, tool));
                continue;
            }

            var rule = ProviderToolRules.RuleFor(tool.Name);
            if (!presentByRule.TryGetValue(rule.Name, out var present))
            {
                present = [];
                presentByRule.Add(rule.Name, present);
                order.Add((rule, tool));
            }

            present.Add(tool);
        }

        var foreignNames = order
            .Where(item => item.Rule is null)
            .Select(item => item.Tool.ProviderName)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var (rule, tool) in order)
        {
            // A name another server already uses stays with that server; the
            // built-in tool then keeps the opaque alias it always had.
            if (rule is null || foreignNames.Contains(rule.Name))
            {
                tools.Add(tool);
                foreach (var shadowed in rule is null ? [tool] : presentByRule[rule.Name])
                {
                    if (!ReferenceEquals(shadowed, tool))
                    {
                        tools.Add(shadowed);
                    }
                }

                continue;
            }

            var entry = new Entry(rule, [.. presentByRule[rule.Name]]);
            _entriesByProviderName.Add(rule.Name, entry);
            tools.Add(entry.Definition);
        }

        Tools = tools.ToImmutable();
        var advertised = Tools
            .Select(tool => tool.ProviderName)
            .ToHashSet(StringComparer.Ordinal);
        _internalByOwnName = internalTools
            .Where(tool => ProviderToolRules.IsBuiltIn(tool.Name))
            .GroupBy(tool => tool.Name.Replace('.', '_'), StringComparer.Ordinal)
            .Where(group => !advertised.Contains(group.Key) && group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Name, StringComparer.Ordinal);
    }

    /// <summary>The definitions sent to the provider.</summary>
    public ImmutableArray<AgentToolDefinition> Tools { get; }

    public static ProviderToolManifest For(ImmutableArray<AgentToolDefinition> internalTools)
    {
        if (internalTools.IsDefaultOrEmpty)
        {
            return new ProviderToolManifest([]);
        }

        var key = ImmutableCollectionsMarshal.AsArray(internalTools)!;
        return Cache.GetValue(key, array =>
        {
            var manifest = new ProviderToolManifest(
                ImmutableCollectionsMarshal.AsImmutableArray(array));
            Sources.AddOrUpdate(
                ImmutableCollectionsMarshal.AsArray(manifest.Tools)!,
                array);
            return manifest;
        });
    }

    /// <summary>
    /// The internal tools a provider-facing manifest was made from, for
    /// inspecting what a run advertised behind what a provider received.
    /// Tools no manifest produced are returned as they are.
    /// </summary>
    public static ImmutableArray<AgentToolDefinition> InternalToolsBehind(
        ImmutableArray<AgentToolDefinition> providerTools) =>
        !providerTools.IsDefaultOrEmpty
        && Sources.TryGetValue(
            ImmutableCollectionsMarshal.AsArray(providerTools)!,
            out var internalTools)
            ? ImmutableCollectionsMarshal.AsImmutableArray(internalTools)
            : providerTools;

    /// <summary>
    /// Whether a call under this name is translated: a tool this manifest
    /// advertises, or an internal tool behind one called by its own name.
    /// </summary>
    public bool Translates(string providerName) =>
        _entriesByProviderName.ContainsKey(providerName)
        || _internalByOwnName.ContainsKey(providerName);

    /// <summary>
    /// Translates a model's call to the internal tool and arguments it stands
    /// for. A name this manifest does not translate is returned unchanged.
    /// </summary>
    public (string ToolName, JsonElement Arguments) ToInternal(
        string providerName,
        JsonElement arguments)
    {
        if (!_entriesByProviderName.TryGetValue(providerName, out var entry))
        {
            // A model that has seen an internal tool's own name, in a result
            // or a summary of an earlier turn, may call it directly. That is
            // the same internal tool with the same authorization, so it is
            // understood instead of failing the turn as an unknown tool.
            return (_internalByOwnName.GetValueOrDefault(providerName, providerName), arguments);
        }

        if (arguments.ValueKind != JsonValueKind.Object)
        {
            return (entry.Present[0].Name, arguments);
        }

        if (entry.IsSequence)
        {
            return (
                entry.Present[0].Name,
                MapSequenceSteps(arguments, step => ToInternal(step.Tool, step.Arguments)));
        }

        return entry.Rule.IsRename
            ? (entry.Present[0].Name, arguments)
            : entry.Select(arguments);
    }

    /// <summary>
    /// The name a model sees for an internal tool, whatever its arguments.
    /// </summary>
    public string ProviderNameOf(string internalName)
    {
        if (!ProviderToolRules.IsBuiltIn(internalName))
        {
            return internalName;
        }

        var name = ProviderToolRules.RuleFor(internalName).Name;
        return IsTakenByAnotherTool(name) ? internalName : name;
    }

    private bool IsTakenByAnotherTool(string providerName) =>
        !_entriesByProviderName.ContainsKey(providerName)
        && Tools.Any(tool => string.Equals(tool.ProviderName, providerName, StringComparison.Ordinal));

    /// <summary>
    /// Spells an internal call from the transcript as the call a model would
    /// write against this manifest.
    /// </summary>
    public (string ToolName, JsonElement Arguments) ToProvider(
        string internalName,
        JsonElement arguments)
    {
        if (!ProviderToolRules.IsBuiltIn(internalName)
            || arguments.ValueKind != JsonValueKind.Object)
        {
            return (internalName, arguments);
        }

        var rule = ProviderToolRules.RuleFor(internalName);
        if (IsTakenByAnotherTool(rule.Name))
        {
            return (internalName, arguments);
        }

        if (string.Equals(internalName, IntrinsicAgentTools.RunSequence, StringComparison.Ordinal))
        {
            return (
                rule.Name,
                MapSequenceSteps(arguments, step => ToProvider(step.Tool, step.Arguments)));
        }

        if (rule.IsRename)
        {
            return (rule.Name, arguments);
        }

        // A call that still carries a selecting field is one no internal
        // tool was selected for: it was refused, and it is shown again as the
        // model wrote it, without the empty fields added to refuse it.
        if (rule.Selectors.Any(selector => arguments.TryGetProperty(selector.Property, out _)))
        {
            return (rule.Name, WithoutEmptySelectors(rule, arguments));
        }

        var variant = rule.Variants
            .Where(candidate =>
                string.Equals(candidate.InternalName, internalName, StringComparison.Ordinal)
                && candidate.Preset.All(preset =>
                    arguments.TryGetProperty(preset.Key, out var value)
                    && value.ValueKind == JsonValueKind.String
                    && value.ValueEquals(preset.Value)))
            .MaxBy(candidate => candidate.Preset.Length);
        if (variant is null)
        {
            return (rule.Name, arguments);
        }

        // A selector is left off only where this run offers no choice and the
        // call is one of the tools it does offer. A call saved while the
        // conversation had other tools keeps the word that tells them apart.
        _entriesByProviderName.TryGetValue(rule.Name, out var entry);
        var offered = entry?.IsPresent(internalName) == true;
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            for (var index = 0; index < rule.Selectors.Length; index++)
            {
                var selector = rule.Selectors[index];
                var value = variant.SelectorValues[index];
                if (string.Equals(value, selector.Default, StringComparison.Ordinal)
                    || (offered && entry!.IsImplied(index)))
                {
                    continue;
                }

                if (selector.IsFlag)
                {
                    writer.WriteBoolean(
                        selector.Property,
                        string.Equals(value, "true", StringComparison.Ordinal));
                }
                else
                {
                    writer.WriteString(selector.Property, value);
                }
            }

            foreach (var property in arguments.EnumerateObject())
            {
                if (!variant.Preset.Any(preset => property.NameEquals(preset.Key)))
                {
                    property.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
        }

        return (rule.Name, Parse(buffer.WrittenMemory));
    }

    private static JsonElement WithoutEmptySelectors(ProviderToolRule rule, JsonElement arguments)
    {
        if (!arguments.EnumerateObject().Any(property =>
                property.Value.ValueKind == JsonValueKind.Null
                && rule.Selectors.Any(selector => property.NameEquals(selector.Property))))
        {
            return arguments;
        }

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            foreach (var property in arguments.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Null
                    || !rule.Selectors.Any(selector => property.NameEquals(selector.Property)))
                {
                    property.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
        }

        return Parse(buffer.WrittenMemory);
    }

    /// <summary>
    /// Names the steps in a sequence's receipt the way a model wrote them. A
    /// receipt carries each step's internal tool name, which is what the
    /// runtime ran and what an external caller of the same sequence expects.
    /// </summary>
    public string SequenceReceiptToProvider(string receipt)
    {
        try
        {
            using var document = JsonDocument.Parse(receipt);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("results", out var results)
                || results.ValueKind != JsonValueKind.Array)
            {
                return receipt;
            }

            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            {
                writer.WriteStartObject();
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (!property.NameEquals("results"))
                    {
                        property.WriteTo(writer);
                        continue;
                    }

                    writer.WriteStartArray("results");
                    foreach (var step in results.EnumerateArray())
                    {
                        if (step.ValueKind != JsonValueKind.Object)
                        {
                            step.WriteTo(writer);
                            continue;
                        }

                        writer.WriteStartObject();
                        foreach (var stepProperty in step.EnumerateObject())
                        {
                            if (stepProperty.NameEquals("tool")
                                && stepProperty.Value.ValueKind == JsonValueKind.String)
                            {
                                writer.WriteString(
                                    "tool",
                                    ProviderNameOf(stepProperty.Value.GetString()!));
                            }
                            else
                            {
                                stepProperty.WriteTo(writer);
                            }
                        }

                        writer.WriteEndObject();
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
        }
        catch (JsonException)
        {
            return receipt;
        }
    }

    private static JsonElement MapSequenceSteps(
        JsonElement arguments,
        Func<(string Tool, JsonElement Arguments), (string ToolName, JsonElement Arguments)> map)
    {
        if (!arguments.TryGetProperty("steps", out var steps)
            || steps.ValueKind != JsonValueKind.Array)
        {
            return arguments;
        }

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            foreach (var property in arguments.EnumerateObject())
            {
                if (!property.NameEquals("steps"))
                {
                    property.WriteTo(writer);
                    continue;
                }

                writer.WriteStartArray("steps");
                foreach (var step in steps.EnumerateArray())
                {
                    if (step.ValueKind != JsonValueKind.Object
                        || !step.TryGetProperty("tool", out var tool)
                        || tool.ValueKind != JsonValueKind.String
                        || !step.TryGetProperty("arguments", out var stepArguments)
                        || stepArguments.ValueKind != JsonValueKind.Object)
                    {
                        step.WriteTo(writer);
                        continue;
                    }

                    var mapped = map((tool.GetString()!, stepArguments));
                    writer.WriteStartObject();
                    foreach (var stepProperty in step.EnumerateObject())
                    {
                        if (stepProperty.NameEquals("tool"))
                        {
                            writer.WriteString("tool", mapped.ToolName);
                        }
                        else if (stepProperty.NameEquals("arguments"))
                        {
                            writer.WritePropertyName("arguments");
                            mapped.Arguments.WriteTo(writer);
                        }
                        else
                        {
                            stepProperty.WriteTo(writer);
                        }
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return Parse(buffer.WrittenMemory);
    }

    private static JsonElement Parse(ReadOnlyMemory<byte> utf8Json)
    {
        using var document = JsonDocument.Parse(utf8Json);
        return document.RootElement.Clone();
    }

    private sealed class Entry
    {
        private readonly ImmutableArray<ImmutableArray<string>> _presentValues;

        public Entry(ProviderToolRule rule, ImmutableArray<AgentToolDefinition> present)
        {
            Rule = rule;
            Present = present;
            IsSequence = string.Equals(
                present[0].Name,
                IntrinsicAgentTools.RunSequence,
                StringComparison.Ordinal);
            _presentValues =
            [
                .. rule.Selectors.Select((_, index) => rule.Variants
                    .Where(variant => IsPresent(variant.InternalName))
                    .Select(variant => variant.SelectorValues[index])
                    .Distinct(StringComparer.Ordinal)
                    .ToImmutableArray()),
            ];
            Definition = BuildDefinition();
        }

        public ProviderToolRule Rule { get; }

        public ImmutableArray<AgentToolDefinition> Present { get; }

        public bool IsSequence { get; }

        public AgentToolDefinition Definition { get; }

        /// <summary>
        /// A selector with a single possible value in this run is not shown:
        /// there is nothing for a model to choose.
        /// </summary>
        public bool IsImplied(int selectorIndex) => _presentValues[selectorIndex].Length == 1;

        public (string ToolName, JsonElement Arguments) Select(JsonElement arguments)
        {
            var values = new string?[Rule.Selectors.Length];
            var valid = true;
            for (var index = 0; index < values.Length; index++)
            {
                var selector = Rule.Selectors[index];
                if (arguments.TryGetProperty(selector.Property, out var supplied))
                {
                    values[index] = (selector.IsFlag, supplied.ValueKind) switch
                    {
                        (true, JsonValueKind.True) => "true",
                        (true, JsonValueKind.False) => "false",
                        (false, JsonValueKind.String) => supplied.GetString(),
                        _ => null,
                    };
                }
                else
                {
                    values[index] = IsImplied(index)
                        ? _presentValues[index][0]
                        : selector.Default;
                }

                valid &= values[index] is { } value
                    && _presentValues[index].Contains(value, StringComparer.Ordinal);
            }

            var variant = valid
                ? Rule.Variants.FirstOrDefault(candidate =>
                    IsPresent(candidate.InternalName)
                    && candidate.SelectorValues.AsSpan().SequenceEqual(values, StringComparer.Ordinal))
                : null;

            // A field this tool sets itself is not in its schema. A model
            // that supplies one anyway is refused unless it only repeats what
            // the selected tool sets: a click that also says "right" would
            // otherwise run something other than what its action names.
            if (variant is not null
                && arguments.EnumerateObject().Any(property =>
                    IsPreset(property.Name)
                    && !variant.Preset.Any(preset =>
                        property.NameEquals(preset.Key)
                        && property.Value.ValueKind == JsonValueKind.String
                        && property.Value.ValueEquals(preset.Value))))
            {
                variant = null;
            }
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            {
                writer.WriteStartObject();
                if (variant is null)
                {
                    // No internal tool matches. The selecting fields stay in,
                    // spelled out even when the model left one off, so the
                    // tool's own parser refuses the call as an unknown field
                    // instead of running whichever tool happens to be first.
                    foreach (var selector in Rule.Selectors)
                    {
                        if (!arguments.TryGetProperty(selector.Property, out _))
                        {
                            writer.WriteNull(selector.Property);
                        }
                    }
                }

                foreach (var preset in variant?.Preset ?? [])
                {
                    writer.WriteString(preset.Key, preset.Value);
                }

                foreach (var property in arguments.EnumerateObject())
                {
                    if (variant is null
                        || (!Rule.Selectors.Any(selector => property.NameEquals(selector.Property))
                            && !IsPreset(property.Name)))
                    {
                        property.WriteTo(writer);
                    }
                }

                writer.WriteEndObject();
            }

            return (variant?.InternalName ?? Present[0].Name, Parse(buffer.WrittenMemory));
        }

        private bool IsPreset(string property) =>
            Rule.Variants.Any(variant => variant.Preset.Any(preset =>
                string.Equals(preset.Key, property, StringComparison.Ordinal)));

        public bool IsPresent(string internalName) =>
            Present.Any(tool => string.Equals(tool.Name, internalName, StringComparison.Ordinal));

        private AgentToolDefinition BuildDefinition()
        {
            var description = Rule.Description
                ?? ProviderToolRules.DescriptionFor(
                    Rule.Variants[0].InternalName,
                    Present[0].Description);
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            {
                if (IsSequence)
                {
                    WriteSequenceSchema(writer);
                }
                else
                {
                    WriteSchema(writer);
                }
            }

            return new AgentToolDefinition(Rule.Name, description, buffer.WrittenMemory);
        }

        private void WriteSchema(Utf8JsonWriter writer)
        {
            var schemas = Present
                .Select(tool => ProviderToolSchema.Trim(tool.InputSchema))
                .ToArray();
            var properties = new List<(string Name, JsonElement Schema)>();
            foreach (var schema in schemas)
            {
                if (!schema.TryGetProperty("properties", out var declared)
                    || declared.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                foreach (var property in declared.EnumerateObject())
                {
                    if (IsPreset(property.Name))
                    {
                        continue;
                    }

                    var existing = properties.FindIndex(candidate =>
                        string.Equals(candidate.Name, property.Name, StringComparison.Ordinal));
                    if (existing < 0)
                    {
                        properties.Add((property.Name, property.Value));
                    }
                    else
                    {
                        properties[existing] = (
                            property.Name,
                            WithEveryChoice(properties[existing].Schema, property.Value));
                    }
                }
            }

            var required = schemas
                .Select(schema => schema.TryGetProperty("required", out var names)
                    && names.ValueKind == JsonValueKind.Array
                        ? names.EnumerateArray()
                            .Where(name => name.ValueKind == JsonValueKind.String)
                            .Select(name => name.GetString()!)
                            .ToArray()
                        : [])
                .Aggregate((left, right) => [.. left.Intersect(right, StringComparer.Ordinal)])
                .Where(name => !IsPreset(name))
                .ToArray();

            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            for (var index = 0; index < Rule.Selectors.Length; index++)
            {
                if (IsImplied(index))
                {
                    continue;
                }

                var selector = Rule.Selectors[index];
                writer.WriteStartObject(selector.Property);
                writer.WriteString("type", selector.IsFlag ? "boolean" : "string");
                if (!selector.IsFlag)
                {
                    writer.WriteStartArray("enum");
                    foreach (var value in _presentValues[index])
                    {
                        writer.WriteStringValue(value);
                    }

                    writer.WriteEndArray();
                }

                if (selector.Description is not null)
                {
                    writer.WriteString("description", selector.Description);
                }

                writer.WriteEndObject();
            }

            foreach (var (name, schema) in properties)
            {
                writer.WritePropertyName(name);
                var replacement = Rule.Variants
                    .Select(variant => ProviderToolRules.TryGetPropertySchema(
                        variant.InternalName,
                        name))
                    .FirstOrDefault(found => found is not null);
                if (replacement is not null)
                {
                    writer.WriteRawValue(replacement);
                }
                else
                {
                    schema.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
            var requiredSelectors = Rule.Selectors
                .Where((selector, index) => !IsImplied(index) && selector.Default is null)
                .Select(selector => selector.Property)
                .ToArray();
            if (requiredSelectors.Length + required.Length > 0)
            {
                writer.WriteStartArray("required");
                foreach (var name in requiredSelectors.Concat(required))
                {
                    writer.WriteStringValue(name);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        /// <summary>
        /// Folded tools can each be limited to their own panels; the shared
        /// field then offers every panel any of them accepts.
        /// </summary>
        private static JsonElement WithEveryChoice(JsonElement first, JsonElement second)
        {
            if (first.ValueKind != JsonValueKind.Object
                || second.ValueKind != JsonValueKind.Object
                || !first.TryGetProperty("enum", out var firstChoices)
                || !second.TryGetProperty("enum", out var secondChoices)
                || firstChoices.ValueKind != JsonValueKind.Array
                || secondChoices.ValueKind != JsonValueKind.Array)
            {
                return first;
            }

            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            {
                writer.WriteStartObject();
                foreach (var keyword in first.EnumerateObject())
                {
                    if (!keyword.NameEquals("enum"))
                    {
                        keyword.WriteTo(writer);
                        continue;
                    }

                    writer.WriteStartArray("enum");
                    var seen = new List<JsonElement>();
                    foreach (var choice in firstChoices.EnumerateArray()
                                 .Concat(secondChoices.EnumerateArray()))
                    {
                        if (!seen.Any(known => JsonElement.DeepEquals(known, choice)))
                        {
                            seen.Add(choice);
                            choice.WriteTo(writer);
                        }
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            return Parse(buffer.WrittenMemory);
        }

        private static void WriteSequenceSchema(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            writer.WriteStartObject("steps");
            writer.WriteString("type", "array");
            writer.WriteNumber("maxItems", AgentSequenceIntrinsic.MaximumSteps);
            writer.WriteStartObject("items");
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            writer.WriteStartObject("tool");
            writer.WriteString("type", "string");
            writer.WriteString("description", "The name of another tool; never an agent_ tool.");
            writer.WriteEndObject();
            writer.WriteStartObject("arguments");
            writer.WriteString("type", "object");
            writer.WriteString("description", "Arguments exactly as that tool takes them.");
            writer.WriteEndObject();
            writer.WriteStartObject("delay_ms");
            writer.WriteString("type", "integer");
            writer.WriteNumber("maximum", AgentSequenceIntrinsic.MaximumDelayMilliseconds);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("tool");
            writer.WriteStringValue("arguments");
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("steps");
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
    }
}
