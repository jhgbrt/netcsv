## MODIFIED Requirements

### Requirement: Explicit release step
A version SHALL be released only by `kit release <version>` (the library kit), run on `master` with a clean working
tree equal to `origin/master`. It MUST set the package version in `Directory.Build.props`, turn the `## Unreleased`
section of `docs/RELEASE_NOTES.md` into `## <version>` with the release date, point links to `#unreleased` at the new
section, build and run the tests, commit, tag `v<version>` and push `master` and the tag in one atomic push. It MUST
refuse, changing nothing, when any of those conditions is not met.

#### Scenario: Release
- **WHEN** the maintainer runs `kit release 2.1.0` on a clean, up-to-date `master` whose release notes start with
  `## Unreleased`
- **THEN** the release notes have a `## 2.1.0` section dated today in place of `## Unreleased`
- **AND** commit "Release 2.1.0" and tag `v2.1.0` are on `origin`

#### Scenario: Nothing to release
- **WHEN** the release notes have no `## Unreleased` section
- **THEN** the release stops with a message and changes, commits and pushes nothing

#### Scenario: Local changes
- **WHEN** the working tree has changes or `master` differs from `origin/master`
- **THEN** the release stops with a message and changes, commits and pushes nothing
