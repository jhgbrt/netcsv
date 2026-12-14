# Release notes

Net.Code.Csv follows semantic versioning: a minor or patch version does not break code that compiles against an earlier version with the same major number.

## 6.1.0

Bug fixes, and more forgiving column names.

### Fixed

- **Reading the same type with another culture.** Typed reading reused the conversions of the first read of a type: after reading `Price` with the invariant culture, reading it again with `cultureInfo: nl-BE` turned `1,5` into `15`. Every read now converts with its own culture. The same applied to two schemas of the same shape with different cultures or conversion functions.
- **`AsEnumerable<T>()` without a schema** ignored the culture of the reader and always used the invariant culture.
- **A line break at the end of the file** started an extra, empty result set with `EmptyLineAction.NextResult`, so `NextResult()` returned `true` once too often. Several empty lines in a row now also separate two result sets like one.

### Changed

- **Column names are matched ignoring case** when there is no exact match: in typed reading, in `GetOrdinal` and in the data reader's indexer. Before, a header `name` did not match a property `Name`, and the property silently took the column at its own position.
- **`GetOrdinal` throws for an unknown name** when the reader has a schema, as it already did without one. Before, it returned `-1`.
- The XML documentation now gives the right default for `escape` (`"`, so quotes are doubled) and says that the writer quotes only the fields that need it.

## 6.0.0

A rebuilt, faster parser and typed reader, `TimeSpan` columns, and the `CsvBehaviour.Strict()` and `CsvBehaviour.Forgiving()` presets. The [design notes](design/README.md) describe the work. `CsvBehaviour.Parser` and `CsvParserKind` remain for source compatibility but have no effect: there is only one parser.
