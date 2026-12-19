## 1. Schema

- [x] 1.1 Confirm that typed reading supports positional records with `[property: Column]` and `[property: CsvFormat]`;
      add a test `TypedReadingTests.PositionalRecord_WithPropertyAttributes_Maps` if none exists
- [x] 1.2 Implement `CsvInspection.ToSchema()` via `CsvSchemaBuilder`; test `SchemaExportTests.ToSchema_ReadsInferredTypes`
      (spec scenario with decimal comma, empty value and dates)

## 2. C# source

- [x] 2.1 Identifier rules; tests `IdentifierTests` (space, leading digit, collision, missing header)
- [x] 2.2 Implement `ToCSharp` with nullable types, `Column`/`CsvFormat` attributes, `// check:` comments and the
      trailing dialect comment; snapshot tests `ToCSharpTests` for each spec scenario
- [x] 2.3 Round-trip test: compile the generated source with Roslyn in the test project, read the input with it, and
      compare with the values read through `ToSchema()`

## 3. Docs and release

- [x] 3.1 Add the "From inspection to a record" section to `docs/INSPECTING.md` and link it from `docs/SCHEMAS.md`
- [x] 3.2 Update RELEASE_NOTES.md
- [x] 3.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
