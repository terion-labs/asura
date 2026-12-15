# ADR 0063: A provider-facing tool manifest in front of the internal one

## Status

Accepted — 2026-12-15.

## Context

A workspace-scoped run advertises every panel family at once, so that a panel
created mid-turn is usable immediately and the tool list never changes during
a conversation (a changed list invalidates the provider's prompt cache). That
manifest was 103 tools and about 70,000 characters of names, descriptions and
schemas: roughly 24,000 tokens sent with every request, before the user had
typed anything.

Three things made it that large:

- Many narrow tools. Terminal input existed twice, once per kind of terminal,
  and operations that differ by one word were separate tools (`submit_text`,
  `paste`, `send_text`; `back`, `forward`, `reload`, `stop`; eight desktop
  element actions).
- Repeated text. Rules that hold for a whole family, such as how long a
  desktop ref lives or that panel content is untrusted, were written into
  each tool's description.
- Schemas written for the parser. Every identifier carried `minLength`,
  `maxLength` and `additionalProperties: false`, which the argument parser
  enforces anyway and which tell a model nothing.

It was also harder to use than it looked. Internal tool names contain a dot,
which no provider accepts in a tool name, so every built-in tool reached the
model as `tool_` followed by sixty hexadecimal characters. The system prompt
and the descriptions referred to tools by names the model never saw.

Renaming or merging the internal tools is not an option. An internal tool
name is the identity that policy, capabilities, approvals, audit records, the
external MCP surface and saved conversations are keyed by, and tools that
look alike differ in what they may do: `terminal.send_keys` is a mutation,
`terminal.send_chord` is destructive, and the pod terminal tools require a
different capability from the local ones.

## Decision

### Two manifests

The runtime keeps building the internal manifest exactly as before.
`ProviderToolSurface`, an `IAgentProvider` decorator the runtime puts closest
to the real provider, shows the provider a second manifest compiled from it
by `ProviderToolManifest`:

- **Names.** A built-in tool is shown under its own name with dots written as
  underscores (`terminal_read_screen`). A tool from elsewhere, such as an MCP
  server's, already has a provider-safe name and is shown exactly as supplied.
  If such a tool has the name a built-in tool would take, the built-in tool
  keeps its opaque alias.
- **Folding.** `ProviderToolRules` lists the internal tools shown as one tool,
  and the field that selects among them: `terminal_send` with `mode`,
  `terminal_find` with `scope`, `browser_navigate` and `browser_click` with
  `action`, `desktop_act` with `action`, `files_read` with `what`,
  `docker_files` with `action`, and a `pod` flag on the ten terminal input
  tools that exist for both kinds of terminal. A selector with one possible
  value in a run is not shown.
- **Schemas.** `ProviderToolSchema` drops the bounds only the parser needs and
  keeps what guides a call: enums, patterns that carry meaning, limits on how
  much text or how many items a call may carry, and small numeric ranges.
- **Descriptions.** Each says what the tool does, when to use it and how it
  differs from its neighbour. A rule shared by a family is stated once, on
  the tool that starts the interaction or in the system prompt.

The surface translates in both directions. A call the model makes is turned
into the internal tool and arguments it stands for before the kernel sees it.
A call in the transcript, and the provider's own replay record of it, is
spelled back the way the model would write it. Nothing behind the surface
sees a provider-facing name.

### What does not change

- Authorization. A folded tool resolves to exactly one internal tool before
  policy runs, so each call is authorized, approved and audited as that tool.
- Enforcement. Every bound removed from a provider-facing schema is still
  enforced by the tool's own parser.
- Saying no. A call whose selecting field names no offered tool keeps that
  field, and so does a call that supplies a field the folded tool sets itself
  with a different value (a `click` that also says `right`). No internal
  schema declares a selecting field, and the runtime now refuses a call with
  an undeclared field before anything else happens: before the user is asked
  to turn a capability on, before policy, before the parser. The model gets
  `invalid_tool_arguments` and nothing is recorded against a tool it did not
  choose.
- Strictness. Arguments with a repeated field are not translated, so the
  kernel refuses them as it always has instead of the surface letting the
  last copy choose the tool.
- Saved conversations. Checkpoints still record internal tool names and their
  opaque aliases; a model that calls a tool by its old alias is still
  understood. So is one that calls a folded internal tool by its own name
  (`terminal_submit_text`), which it may have read in a result or a summary:
  that is the same internal tool with the same authorization, and failing the
  whole turn as an unknown tool would help nobody.
- The external MCP surface, which serves the internal definitions.

### Guardrail

`ProviderToolManifestTests` records the size of the workspace manifest per
family and fails when a family outgrows its budget. Tool text is paid for on
every turn of every conversation, so growth has to be a decision.

## Consequences

The workspace manifest is 73 tools and about 31,400 characters, less than
half of what it was, and the model reads tool names it can match against the
system prompt.

A tool call is handed to the kernel when its arguments are complete, not as
they stream, because the internal tool is known only once the selecting field
has been read. Nothing shown to the user depended on the partial arguments.

The provider's own record of a turn is respelled in both directions. Should a
respelled record no longer fit the limits of a replay state, it is dropped and
that turn replays from its plain calls and text.

Not done here, on purpose:

- Loading tool families on demand. It changes the tool list mid-conversation,
  which breaks prompt caching.
- Replacing the three browser revision arguments with one token. After the
  schema trim it would save a few dozen tokens, and it would add a second
  spelling of the same state to every browser result.
- Deciding the kind of terminal from the panel instead of the `pod` flag.
  That is a change to how authorization picks a capability and deserves its
  own review.
- Measuring tool-call accuracy before and after on the models people run.
  The repository has no harness for that yet.
