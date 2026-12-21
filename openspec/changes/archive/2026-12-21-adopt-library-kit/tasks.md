## 1. Build

- [x] 1.1 `<Version>` in `Directory.Build.props` (no `Version.props`); `build/Kit.props` and `build/Kit.targets`
      imported; the projects keep their target frameworks, the licence and their real exceptions; both packages are
      packable
- [x] 1.2 Code style at the kit's level: `CI=true dotnet build -c Release` with no warnings, `dotnet format
      --verify-no-changes` clean, no public API change
- [x] 1.3 Central package management (`Directory.Packages.props`)

## 2. Tests

- [x] 2.1 TUnit instead of xUnit, on Microsoft.Testing.Platform (`global.json`): the same 1,466 tests in
      `Net.Code.Csv.Tests.Unit` and 182 in `Net.Code.Csv.Tool.Tests`
- [x] 2.2 xUnit's meaning kept: collections in order, exact exception types, ordinal strings, one test at a time with
      `EncodingFallbackTests` first (D1)

## 3. Site

- [x] 3.1 `Net.Code.Csv.Site` on `CoCreative.DocSite` (`DocSite.Run`); the old builder and theme removed
- [x] 3.2 `docs/site.json`: repository, site address, NuGet, licence, favicon, search; `llms.txt` builds
- [x] 3.3 `docs/FOR_AGENTS.md` in Get started; `{{version}}` on the home and install pages; Reference ends with the
      release notes and All pages
- [x] 3.4 `kit site`: no errors, the playground gets the site's header, the pages differ from the old site only where
      intended

## 4. Workflows, release and repository

- [x] 4.1 `kit.json` (with .NET 10 for the tests) and `kit sync`; no `tools/ci-extra.sh` needed; `code_metrics.yml`
      removed (D2)
- [x] 4.2 `tools/release.sh` and `tools/build-site.sh` removed; spec `package-release` names `kit release`
- [x] 4.3 Every link points to `co-creative/netcsv`; `## Unreleased` in `docs/RELEASE_NOTES.md`; `LICENSE`

## 5. Agents

- [x] 5.1 `apm.yml` with `co-creative-library#v0.7.1` and the roslynk and microsoft-learn servers;
      `.apm/instructions/netcsv.instructions.md`; `apm install` and `apm compile`
- [x] 5.2 `openspec update`; `openspec/config.yaml` describes the kit, TUnit and the site

## 6. Verify

- [x] 6.1 `dotnet test --solution Net.Code.Csv.slnx -c Release`
- [x] 6.2 `kit check`: aligned
