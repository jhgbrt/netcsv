## Why

The co-creative .NET libraries (netcsv, netdiff, netgraph, netdocs and netdata) each had their own copy of the build
properties, the site builder, the workflows and the release script, and they drifted. The shared library kit
(`co-creative/library-kit`: the `kit` tool and the `CoCreative.DocSite` package) now holds those parts, and
`kit check` in CI fails when a library drifts from it. This repository moves onto the kit, as netdiff did first. It
also moved from `jhgbrt/netcsv` to `co-creative/netcsv`.

## What Changes

- **Build.** The version moves from `Version.props` to `Directory.Build.props`; `build/Kit.props` and
  `build/Kit.targets` (written by `kit sync`) give the language, nullable, analyzers, code style, package metadata,
  SourceLink, symbols, the package README and package validation. The library keeps nullable annotations off (its
  public API is not annotated). Package versions are central (`Directory.Packages.props`). Code style is at the
  kit's level: `.editorconfig`, a warning-free build with warnings as errors in CI, `dotnet format` clean (the
  missing XML documentation of the public API is written).
- **Tests.** TUnit on Microsoft.Testing.Platform instead of xUnit, with the same tests (D1).
- **Site.** `Net.Code.Csv.Site` is a host on `CoCreative.DocSite` (`DocSite.Run`); the repository's own builder and
  theme are gone. The site gains `llms.txt` and the Markdown of each page, a `FOR_AGENTS.md` page, and the
  co-creative header and footer; it is built by `kit site`.
- **Workflows and release.** `kit.json` describes the repository; `kit sync` writes `ci.yml`, `pages.yml`,
  `release.yml`, `dependabot-merge.yml`, `.github/dependabot.yml`, `.co-creative.yml`, `nuget.config`, `global.json`
  and `RELEASING.md`. Nothing is left for `tools/ci-extra.sh`. `kit release` replaces `tools/release.sh`, and
  `kit site` replaces `tools/build-site.sh`. `code_metrics.yml` is removed (D2).
- **Agents.** `apm.yml` takes the harness package `co-creative-library#v0.7.1`; the rules of this repository move to
  `.apm/instructions/netcsv.instructions.md`, and `AGENTS.md` is compiled. The OpenSpec tool files are regenerated.
- **Repository.** Every link points to `github.com/co-creative/netcsv` and `co-creative.github.io/netcsv`; the
  release notes keep their history. `LICENSE` holds the MIT licence the packages declare.

Not changed: the public API, the package IDs and the namespaces, the targets and the dependencies of the packages,
the `netcsv` commands and MCP tools, and the playground's behaviour.

## Impact

- Users: the new site address, the new repository address (GitHub redirects the old one), `llms.txt` and the agents
  page (`## Unreleased` in `docs/RELEASE_NOTES.md`). No API or behaviour change.
- Maintainers: restoring needs the co-creative feed (`nuget.config`; `RELEASING.md`, "Setup"); releases are
  `kit release <version>`; shared files change in the kit, not here.
- Spec `package-release`: the release step is `kit release` instead of `tools/release.sh`.
