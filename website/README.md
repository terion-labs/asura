# Asura website

The marketing site for Asura, served from GitHub Pages.

Nuxt with a static build target. No server; `pnpm generate` writes plain
files to `.output/public`.

## Structure

- `/` presents Asura directly: a real multi-view app showcase, why Asura
  replaces a stack of separate tools, the interactive
  10-panel tour, session continuity (`tmux`/Screen reconnects, saved screens,
  command palette, Quick Terminal), per-workspace VPNs and VM isolation, the
  optional AI agent with explicit approvals, security and encryption
  (`/#security`), real-world use cases, platform downloads, and FAQ.
- `/for/<slug>` provides standalone use-case and ad landing pages
  (`remote-servers`, `devops`, `client-work`, `full-stack`, `ai-agent`)
  defined in `app/content/use-cases.ts`, each with a tailored hero,
  before/after comparison, three concrete real-world examples, direct
  downloads, and audience-specific FAQ.
- `/workspace` covers all 10 panels, session continuity and saved screens,
  network and VM isolation boundaries, local encryption and Keychain storage,
  and full database/protocol/platform compatibility.
- `/security` covers local encryption, credential handling, workspace isolation,
  VPN failure, agent access, and outgoing data. The homepage keeps its
  `/#security` overview and links to the full page.
- `/ai` explains how the optional in-process AI agent works across terminals,
  SSH-routed browsers, and governed desktop automation, automatic model
  selection (`Auto`), native CLI agent management and cross-agent delegation
  (`CLI Agents` sidebar and `$ASURA_CLI`), permission levels (`Off`, `Ask`,
  `Auto`, `Full access`), instant keyboard takeover, Keychain secret handling,
  model providers, and the opt-in localhost MCP server.
- `/start` provides macOS and Linux downloads, copy-paste Linux package
  install commands, a 2-minute SSH localhost walkthrough, and platform FAQ.
  `app/content/facts.ts` lists assets, providers, databases and routes.
  Keep it in sync with the registries named in its comments.

The Prism homepage uses theme-specific WebP artwork in `app/assets/images/`.
Each inner page uses `PageHero` with paired files in `public/prism/` named
`<art>-light.webp` and `<art>-dark.webp`. Use cases use the route slug as the
art name. `TopicGuide` provides the section index for longer pages.
The social preview is `public/share.png`. Oxanium, DM Sans,
and IBM Plex Mono are bundled through Fontsource. The prior landscape design
is preserved on `codex/asura-website` at `6f46da75`.

## Localization

The site ships in all 27 languages supported by the Asura desktop app
(`src/Asura.Application/Localization/LocaleResolution.cs`). English lives at the
root (`/`, `/workspace`, …) and the other 26 locales live under lowercase BCP-47
prefixes (`/de`, `/ja/workspace`, `/pt-br/start`, `/zh-hans/security`, …), with
`<html lang>`, canonical URLs, and `hreflang` alternates emitted on every page.

On initial visits to unprefixed URLs, a small script in the page head chooses
the first supported browser language. Choosing a language in the menu saves
it in `asura-language` for future visits, including an explicit choice of
English. Prefixed links always open as written and leave the saved preference
alone. Both detection and manual changes preserve the page, query and anchor.
With JavaScript disabled, unprefixed pages stay in English and the language
links still work.

- Locale metadata and path helpers live in `app/i18n/locales.ts`.
- Message catalogs live in `app/i18n/messages/<slug>.json` and are code-split
  and loaded on demand by `app/i18n/loader.ts` and `app/plugins/i18n.ts`.
- Run `pnpm check:i18n` to verify key parity, placeholders, and inline link keys
  across all 27 message catalogs against `en.json`.
- After `pnpm generate`, run `pnpm check:prerender` with Node 22.6 or newer
  to verify the localized HTML, alternate URLs and browser language selection.

## Develop

```sh
pnpm install
pnpm dev
```

## Compare hero artwork

Prism is the default. Signal uses the same homepage with an alternate pair
of backgrounds and a matching social image. Run these commands from `website/`
to preview Signal separately without changing the default build.

```sh
preview=$(mktemp -d)
cp -R app public package.json pnpm-lock.yaml nuxt.config.ts "$preview/"
cp variants/signal/*.webp "$preview/app/assets/images/"
cp variants/signal/share.png "$preview/public/"
(cd "$preview" && pnpm install --frozen-lockfile && pnpm dev --port 4382)
```

## Build

```sh
pnpm generate
```

The site is built for `https://asura.sh/`. `NUXT_APP_BASE_URL` can override
the root path for previews. `public/CNAME` declares the production domain.
The repository owner manages GitHub Pages custom-domain and DNS settings.

## Deploy

`.github/workflows/website.yml` builds and deploys on every push to `main`
that touches `website/`. It is separate from the application workflows: the
repository gate runs on version tags and the database-viewer workflow is
path-filtered to application sources, so website changes trigger neither.

## Screenshots

Images in `public/shots/` are WebP copies of the website export of the design
QA harness (`artifacts/design-qa/website/`), downscaled to 1760px wide. One
command regenerates all of them, or the routes named as arguments:

```sh
./scripts/export-website-shots.sh
./scripts/export-website-shots.sh workspace-agent settings-workspace-editor-networking
```

It needs `cwebp` (`brew install webp`) and SF Pro Text on the Mac; see
`tools/Asura.DesignQa/README.md`, "Website assets", for where the font is
looked up. Add a route to the script's list when a page starts using it.
