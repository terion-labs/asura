# Asura website

The marketing site for Asura, served from GitHub Pages.

Nuxt with a static build target. No server; `pnpm generate` writes plain
files to `.output/public`.

## Structure

- `/` introduces the infrastructure workspace, the 502 simulation,
  workflow directory, client networks and control over agent actions.
  The [marketing plan](../docs/website-strategy.md) explains the positioning.
- `/workflows/<slug>` guides a visitor through a specific problem.
  Each entry in `app/content/workflows.ts` pairs prerequisites, steps
  and a way to verify the outcome with screenshots from the desktop app.
- `/workspace` covers panel selection, persistence, isolation and compatibility.
- `/ai` explains permission levels, model choice, data flow and MCP.
- `/start` contains the builds, first SSH session and troubleshooting.
  `app/content/facts.ts` lists assets, providers, databases and routes.
  Keep it in sync with the registries named in its comments.

The homepage demo is an illustration with local state and synthetic data.
It executes no commands. The ink landscape is `public/ridge.webp`, and
`public/share.png` is a browser capture of the introduction. Newsreader and
DM Sans are bundled through Fontsource.

The former `/for/` routes are absent from this proposal. Check published
inbound links before deployment. GitHub Pages does not automatically redirect
removed paths.

## Develop

```sh
pnpm install
pnpm dev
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
./scripts/export-website-shots.sh workspace-agent settings-networking
```

It needs `cwebp` (`brew install webp`) and SF Pro Text on the Mac; see
`tools/Asura.DesignQa/README.md`, "Website assets", for where the font is
looked up. Add a route to the script's list when a page starts using it.
