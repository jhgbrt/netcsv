## Context

The move follows netdiff's. Two decisions are specific to this repository.

## Decisions

### D1: The tests under TUnit keep xUnit's meaning

The automatic migration loses meaning in places; each migrated file is reviewed. Collections are compared by
contents in order (`IsEquivalentTo` with `CollectionOrdering.Matching`), exceptions by exact type (`ThrowsExactly`;
`Throws` where xUnit had `ThrowsAny`), strings with the ordinal comparison they named, and xUnit's loose
`Assert.Equivalent` on typed reader values becomes an exact comparison with the column's type. The tests run one at
a time, as under xUnit, in one named `[NotInParallel]` constraint; `EncodingFallbackTests` runs first in it
(`Order = -1`), because it needs the code pages provider unregistered and registration cannot be undone. This replaces
xUnit's alphabetical collection order (`TestCollectionOrderer`).

TUnit's ordinal string comparison showed that the UTF-16 case of `DetectsCommonEncodings` never worked: without a byte
order mark the library reads UTF-16 as UTF-8 with a NUL after every character, which xUnit's culture-sensitive
comparison ignored. The test now writes the byte order mark; detecting UTF-16 without one is a separate change, if
anyone needs it.

Alternatives: run the tests in parallel and isolate the global state. Rejected for this change: it changes what the
tests do, and the suite runs in seconds.

### D2: code_metrics.yml is removed, not kept

It ran `dotnet/samples/github-actions/DotNet.GitHubAction@main`, an unpinned action, with write access to contents
and pull requests, to open pull requests for a `CODE_METRICS.md` that the repository never kept. The kit pins every
action and has no such workflow; no other check used its output.
