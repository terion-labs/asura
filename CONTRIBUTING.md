# Licensing and contributing to Asura

Copyright (c) 2026 Terion Labs and contributors.

Unless a file or component carries separate terms, you may use, modify and
redistribute this repository under the [GNU Affero General Public License,
version 3 only](LICENSE) (`AGPL-3.0-only`). The sample notice in the appendix
of the license illustrates how to apply it. Asura grants version 3 only.

The [section 7 permissions](licenses/THIRD-PARTY-NOTICES.md#additional-permission-under-gnu-agpl-version-3-section-7)
cover only the named dependencies and versions. Third-party code, fonts,
artwork and metadata retain their stated licenses. Earlier MIT releases
remain available under the terms shipped with them. See the
[trademark policy](TRADEMARKS.md) for use of the name and logo.

You may use Asura in a business under the AGPL. Terion Labs can separately
license code for which it holds the necessary rights, including for commercial
Enterprise builds. A separate agreement must identify any additional rights
and modules it covers. Send licensing inquiries to the maintainers via the
[project site](https://asura.sh).

## Submitting changes

1. Base your branch on the target branch and describe what changed and how
   you tested it. Run `./scripts/check.sh --full` for code changes.
2. Identify third-party material, its origin and terms. Include notices,
   source and rebuild instructions where applicable. Flag any dependency
   change that affects the section 7 permissions or release records.
3. Read the [Asura Contributor License Agreement](CLA.md). Each contributor
   must post the acceptance statement from that agreement in the pull request
   using their own account. If an employer owns the work, obtain authority
   to grant the rights first. Do not post private contact details.

Before merging, maintainers must verify each contributor's acceptance for
the submitted work and retain the PR link and agreement revision. Resolve
ownership questions before merging. A bot update or third-party import
requires checking the upstream license and provenance separately.
The agreement applies to contributions submitted for inclusion here.
Running Asura, maintaining a fork and reporting a bug require no CLA.

## Distributing builds

Publish the corresponding source for the exact build, including build and
installation scripts and required dependency sources. Keep the source
available alongside downloads. Official [releases](https://github.com/terion-labs/asura/releases)
link to the exact commit and additional source archives. Include the license,
notices and applicable replacement instructions. Preserve the LGPL relinking
path for [SMBLibrary](licenses/SMBLIBRARY-SOURCE-AND-RELINKING.md), including
in any separately licensed build.

If you modify Asura and users interact with that version remotely over a
network, prominently offer those users free access to its corresponding
source through the network under AGPL section 13. Update links to point
to your actual build. The upstream repository alone cannot supply your
unpublished changes.
