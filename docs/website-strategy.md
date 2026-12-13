# Asura website and launch proposal

13 December 2026 · Product review at 70b0bf83 · Latest downloadable build checked against [v0.1.115](https://github.com/terion-labs/asura/releases/tag/v0.1.115)

## Who should switch first?

Start with the engineer responsible for a service who still has to log into machines to fix it. They can reach the cluster, but the dashboard is private, the database is behind a jump host, and the last deploy just broke the API. They spend the first few minutes assembling a working environment before they even start diagnosing the fault.

Position Asura as **an open-source desktop workspace for infrastructure, with an optional AI agent**. The promise is that the engineer can follow a problem from the browser to its cause, review a change and verify recovery in the same workspace. Show the precise target and the moment they can intervene. Bring-your-own-model support matters once that workflow is credible.

The second audience is consultants and platform engineers who switch between client networks. Give them a different entry point showing the same private hostname on two networks, each with a separate route and login. Full-stack developers and homelab users can try the simpler remote-localhost exercise first.

## What the product can prove

| Moment to demonstrate | What makes it useful | Evidence and limit |
| --- | --- | --- |
| Select an SSH host and open its localhost in Chromium | Inspect a private application beside the shell without planning local port numbers. | [Browser network context](../src/Asura.Browser/CefBrowserNetworkContext.cs). The server must allow forwarding. No Asura daemon is required on the host. |
| Trace a failure across panels | Keep the dashboard, pod logs, terminal and SQL client together. Reopen a saved layout next time. | [Panel capabilities and platform support](../README.md#built-in-panels). Use the cluster’s kubeconfig and the appropriate database connection. One SSH login does not grant access to everything. |
| Review a proposed action and take over the terminal | Keep the person responsible for the service in control, even in interactive programs. | [Human input preemption tests](../tests/Asura.SessionHost.Tests/AgentTerminalSessionHostTests.cs) and [permission checks](agent-tool-sequences-and-mcp.md). Ask, Auto and time-limited access behave differently. Kubernetes access starts off. |
| Route two workspaces independently | Keep client sessions and network routes separate without switching the entire laptop to another VPN. | [Route registry](../src/Asura.Desktop/WorkspaceNetworkRouteRegistry.cs) and [network runtime](../src/Asura.Infrastructure/WorkspaceNetworkRuntime.cs). A proxy-aware app and a whole VM have different guarantees. VM isolation requires macOS 26 on Apple silicon. |
| Bring a model or connect an external agent | Users can keep an existing model setup, including Ollama. External tools can use the same approvals and audit. | [Provider catalog](../src/Asura.Core/AiProviderCatalog.cs) and [local MCP server](agent-tool-sequences-and-mcp.md). Cloud models receive context. The MCP server is opt-in. |

The checked-in app now includes 27 interface languages and workspace-private connection settings. Both changes postdate v0.1.115. Wait for a verified release before advertising them to downloaders. The current Linux build is unsigned, with read-only Docker and no Git panel or isolated workspaces. Windows remains planned. Keep fleet discovery, saved AI runbooks, automated incident investigation, cloud sync and team controls off the feature list until shipped.

## What alternatives already do

These are first-party descriptions reviewed on 13 December, not independent performance tests. Each link supports the adjacent description. Pricing, stars and adoption estimates are unnecessary for deciding the homepage.

| Alternative | What a buyer can already get | What to show in an Asura evaluation |
| --- | --- | --- |
| [RemoteX Desktop](https://remotex.dev/desktop) | Local infrastructure projects spanning SSH, Kubernetes, databases and files with AI approval prompts. The closest overlap in positioning. | Put the private page and its failing backend side by side. Show exactly when a human can interrupt. |
| [Tempest](https://gotempest.app/) | Remote sessions across devices, integrated AI, provider choice and external agents. | Focus on the desktop investigation and simultaneous private networks. People who need mobile continuity have a different buying criterion. |
| [OpsMaxx](https://github.com/OpsMaxx/OpsMaxx) and [OpsDeck](https://github.com/LeoAlecksey/opsdeck) | Open-source operations tools. OpsMaxx highlights SSH, tunnels, database tools and an MCP bridge. OpsDeck brings together clusters, alerts, databases and local AI. | Show one saved environment, one approval and a verified result. Open source and breadth alone are weak differentiators. |
| [Termy](https://termyapp.com/) and [XPipe](https://xpipe.io/) | Termy highlights native Mac operations, agentless inspection and SSH config. XPipe manages remote connections, files and automatic tunnels. | Demonstrate workspace-level routing and an embedded browser on an internal hostname. |
| [cmux](https://cmux.com/docs/ssh), [Wave](https://docs.waveterm.dev/waveai) and [Warp](https://www.warp.dev/) | cmux already routes browser panes through SSH. Wave offers model choice and AI context from terminal widgets. Warp foregrounds coding agents and orchestration. | Show the operator’s path across a cluster, a database and the affected web service. Avoid claiming exclusive remote browsing or AI. |
| [Lens](https://lenshq.io/) | Kubernetes operations, contextual AI and agent governance. | Start outside the cluster on an SSH-only dashboard. End there too. |
| [Termius](https://www.termius.com/pricing) | SSH, SFTP and port forwarding, with paid sync, shared vaults and team controls. | Show why someone would reopen a whole working layout after connecting. Use team coordination as a future commercial hypothesis. |

**The defensible message is the combination.** The most important competitor in interviews is the engineer’s current arrangement of SSH, browser, kubectl, SQL client and VPN. Ask them to perform the same task both ways and explain what they would keep.

## Website decisions

The old first screen stacked an alpha banner, a category label, a long inventory and five badges ahead of the app. Its first screenshot put an example page beside a terminal. The claim about four things a visitor’s terminal cannot do is particularly fragile given cmux and Wave. Give each visit a purpose and move the deep technical inventory to a dedicated evaluation page.

- **Homepage** — “The AI workspace for infrastructure.” The large type and ink landscape make the project recognizable in a shared screenshot. The dark workspace is the focal point. A direct download and an interactive example support readers with different levels of intent.
- **Proof** — The five-step 502 simulation shows a Postgres port mismatch, a rollback approval and a 200 response. It is a teaching example with synthetic data. It executes nothing and measures no model performance. The real app captures below it come from the design QA harness. Follow it with a directory of specific jobs, a two-client network example and a clear explanation of how to take control.
- **Discovery** — Each clip should lead straight to the task it shows. The shared [workflow content](../website/app/content/workflows.ts) defines the prerequisites, steps and successful result. The first screenshot changes with the selected step. The proposal retires the audience-based URLs. Review incoming links before deployment and map any high-traffic old links to the relevant guide.
- **Evaluation** — Give visitors who already have a working setup a way to check what they can keep, what will run locally and what will leave the machine.
- **Activation** — Put platform selection and the first SSH exercise together. The first useful result is seeing a browser refresh arrive in a remote log. It requires no AI account.

| Visitor’s question | Entry point | Next action |
| --- | --- | --- |
| Why did the gateway start returning 502s? | /workflows/failed-deploy | Check the previous logs and the release revision |
| Can I reach my server’s localhost? | /workflows/remote-localhost | Select the SSH host in Browser |
| How do I work on two private networks? | /workflows/client-networks | Verify both tenants and review the isolation boundary |
| Why did an order keep its old status? | /workflows/stale-data | Compare the row, the cached key and the request |
| Does it fit my stack? | /workspace | Inspect the panels, session and routing options |
| Can I trust an agent with production? | /ai | Review permission levels, data flow and MCP |
| What can I try today? | /start | Install a build and verify one private request |

- **Copy experiments** — Test “Debug a 502 without leaving your workspace” with on-call engineers and “Two clients. Two VPNs. One desktop.” with consultants. Compare “Try the 502 demo” against “Walk through a failed deploy”. Keep the platform download unchanged so each test has one variable.

## Launch in three stages

1. **Private alpha now.** Invite 10–20 SSH-heavy operators on supported machines, including Linux users. Watch them install, open a private page and save a useful layout without coaching. Ask where they hesitated, what they thought would be sent to the model, and which tools they reopened afterward. Fix repeated blockers before buying traffic.
2. **Build the proof.** Record one real 45–60 second incident in an isolated test cluster. Show the 502 in the first three seconds. By 15 seconds, show the selected host, pod and previous logs. By 30 seconds, compare the failed port with the database service and check the prior revision. By 45 seconds, show the target, proposed rollback and approval. End on a fresh 200 response. Keep retries visible. Repeat from a clean state, including a denied request and a reconnect. Log manual interventions, correctness, elapsed time and model cost. Use the same fixture for regression testing.
3. **Public launch after the agreed readiness checks.** Verify Windows packaging, macOS and Linux installation, reconnect and restore, and repeatable demo results. Lead with [Show HN](https://news.ycombinator.com/showhn.html) and a working download. The [cmux launch retrospective](https://cmux.com/blog/show-hn-launch) is a useful example of a specific daily frustration that engineers could recognize. Suggested title — “Show HN — Asura, a desktop workspace for debugging across SSH, Kubernetes and SQL”. Explain permissions and limitations in the first comment. Stay available for reports.

Cut 10–15 short clips from real workflows, starting with the 502, two VPNs, keyboard takeover, remote localhost and reconnecting after sleep. Release them in small groups on X, YouTube and relevant communities that allow self-promotion. Disclose authorship. Offer maintainers and developer newsletters the relevant technical clip. Use Product Hunt later with evidence from returning users. Once translations ship, test native-language captions and screenshots in two communities where someone can answer questions before translating the whole site.

## What counts as progress

Aim for **ten people who return within seven days to do their own work**. These are proposed targets, not observed results. Record invited, installed, completed a first task, returned and blocker in a consent-based pilot. Compare the two main entry stories by return rate and interview notes. If people complete the example but fail to connect, prioritize onboarding. If they connect but do not return, ask which task took them back to their old tools.

For public distribution, review release asset counts and voluntary feedback weekly. Downloads include repeat installs and updates. They cannot establish retention. This proposal adds no analytics or in-app tracking. Consider opt-in aggregate measurement later, excluding hostnames, commands, queries and model messages.

Keep the local app free with user-supplied AI. Test willingness to pay for restoring a workspace on another device, then shared access and handoff between operators. Treat encrypted sync, Teams, SSO and centralized policy as interview topics. Publish pricing only after testing demand and the access model. Avoid taking on inference costs before there is evidence customers want bundled AI.
