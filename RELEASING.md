# Releasing

Net.Code.Csv and the `netcsv` tool (`Net.Code.Csv.Tool`) are released together with one version number, set in
`Version.props`.

## Once, before the first release of the tool

- On nuget.org, add `Net.Code.Csv.Tool` to the trusted publishing policy that `Net.Code.Csv` already uses (same
  repository and workflow, `build-and-publish.yml`). Until then the workflow pushes the library and then fails on the
  tool.

## Each release

1. Set the version in `Version.props`; rename "(not yet released)" in `docs/RELEASE_NOTES.md` to the release date.
2. Merge to `master`; CI must pass. The documentation site deploys on push to `master`.
3. Run the "build-and-publish" workflow by hand (Actions → build-and-publish → Run workflow). It builds, tests, packs
   both packages and pushes them to nuget.org.
