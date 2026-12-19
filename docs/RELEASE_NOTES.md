# Release notes

Net.Code.Csv follows semantic versioning: a minor or patch version does not break code that compiles against an earlier version with the same major number.

## 7.0.0 (not yet released)

### Breaking

- **`CsvParserKind` and the `Parser` parameter of `CsvBehaviour` are removed.** They had no effect since 6.0: there is only one parser. `CsvBehaviour` is a positional record, so its constructor and `Deconstruct` lose the last parameter. Fix: remove the argument, such as `Parser: CsvParserKind.V2`, and the `CsvParserKind` value; deconstruct into four values instead of five.
- **A value out of range for its type is a conversion error.** A number too large or too small for its column type, such as `99999999999` for an `int`, now throws `CsvConversionException` (with `LineNumber`, `ColumnName`, `RawValue` and `TargetType`, and the `OverflowException` as `InnerException`) instead of a bare `OverflowException`, in typed reading, `AsEnumerable` and the data reader's getters. With `InvalidRowAction.Skip` its row is left out and recorded in the report with reason `Conversion`, instead of ending the read. Fix: catch `CsvConversionException` (or `FormatException`) where you caught `OverflowException`, and read `InnerException` to tell the two apart. `netcsv validate` reports such a value as a rejected row (exit code 1) instead of exit code 2, and the MCP tool `csv_validate` returns it in the result instead of an error.
- **A literal `null` as third argument of a dialect-first `ReadCsv` method that returns a data reader is ambiguous.** With the report overloads, a call such as `ReadCsv.FromString(dialect, input, null)` matches both the overload with a schema and the one with a `CsvReadReport`, and does not compile (CS0121). This applies to `FromFile`, `FromStream` and `FromString`; the typed methods (`FromString<T>` and the others) are not affected. Fix: name the argument (`schema: null`) or leave it out.

### Breaking

- **Misplaced group separators are rejected.** `decimal`, `double` and `float` conversions (typed reading, schema columns, the data reader's getters, `GetValue` and indexers) accept the culture's group separator only between groups of digits of the culture's group sizes (`1,234,567.5` in the invariant culture, `1,00,000` in `hi-IN`). Before, .NET skipped a group separator anywhere, so a decimal comma read with the invariant culture (the default) gave a value ten or a hundred times too large without error: `12,5` became 125, `0,125` became 125. Such values now throw `CsvConversionException`, with a hint that names the decimal comma; with `InvalidRowAction.Skip` the row is skipped and reported. A separator at the end of the digits (`1,234,`) or doubled (`1,,234`) is also rejected. **Migration:** read such files with the culture they were written in, such as `cultureInfo: new CultureInfo("nl-BE")` or a `CsvDialect` with that culture, or use `CsvInspector` to detect it. `1,234` still reads as 1234 in the invariant culture. See [Culture and numbers](OPTIONS.md#culture-and-numbers).

### Added

- **Inspecting an unknown file.** `CsvInspector.InspectFile`, `InspectStream` and `InspectString` read the start of the input and report the delimiter, header, encoding, decimal and group separators, date formats and column types, each with a confidence, plus the lines that do not fit. `ToString()` gives a short text report. See [Inspecting an unknown file](INSPECTING.md).
- **`CsvDialect`** holds a delimiter, quote, header setting, encoding and culture. Every `ReadCsv` method has a new overload that takes one as its first argument, such as `ReadCsv.FromString<T>(dialect, input)`, so a detected dialect can be read back directly.
- **`CsvConversionException`** says where a field failed to convert and how: `LineNumber`, `FieldNumber`, `ColumnName`, `RawValue`, `TargetType`, `Format` and `Culture`, with the original exception as `InnerException`. For a decimal comma read with a `.` culture, a day-first date read month-first, a yes/no word read as `bool`, and a value that holds several values split by another delimiter, its `Hint` names the likely cause. See [Errors](ERRORS.md#conversion-errors).
- **From inspection to a schema or a record.** `CsvInspection.ToSchema()` returns a `CsvSchema` with the detected types, nullability and date formats; `CsvInspection.ToCSharp(typeName, namespace)` returns the source of a C# record for the columns, with `[Column]` and `[CsvFormat]` where needed and `// check:` comments on uncertain choices. `CsvColumnProfile.FirstNonFittingLine` gives the line of the first value that does not fit a column's type. See [From inspection to a record](INSPECTING.md#from-inspection-to-a-record).
- **The `netcsv` command**, a .NET tool in the new package `Net.Code.Csv.Tool` (`dotnet tool install -g Net.Code.Csv.Tool`). `netcsv inspect <file>` prints the inspection report, or with `--json` a JSON object; `netcsv schema <file>` writes a JSON schema contract (`"netcsv-schema": 1`) with the dialect and the columns, or with `--csharp <TypeName>` a C# record. `--delimiter`, `--has-headers`, `--encoding` and `--max-rows` set values instead of detecting them. `netcsv validate <file> --schema <contract>` reads the whole file with the contract, skips the rows that do not fit and prints the read report, or with `--json` a JSON object; it exits with code 1 when rows were rejected or a column that is not nullable had empty values, so it can gate a pipeline step. Exit code 2 and one line on standard error when a command cannot run. See [The netcsv command](CLI.md).
- **`netcsv mcp`**, an MCP server over standard input and output in the same tool, for agents in hosts without a shell (Claude Desktop, IDE chat). Read-only tools: `csv_inspect`, `csv_schema` and `csv_validate` return the same JSON as the commands (the contract inline or as a file), `csv_preview` returns parsed rows with their line numbers (at most 100 per call). Files are read only under the folders given with `--root` (default: the working directory), after resolving `..` and links; every result is at most 32 KiB and keeps file text out of the server's own summary. See [The netcsv MCP server](MCP.md).
- **`netcsv schema` accepts `--json`**, which has no effect: the contract is JSON already. Agents pass `--json` to every command.
- **`IDataReader.GetLineNumber()`** gives the line number of the current record of a reader created by `ReadCsv`, counted like `CsvConversionException.LineNumber`.
- **Read reports and skipping invalid rows.** Pass a `CsvReadReport` to the new `ReadCsv` overloads that take a dialect and a report, such as `ReadCsv.FromString<T>(dialect, input, report)`, and it counts the rows read and rejected, groups the rejections by reason and column with their first line numbers, and keeps the empty count, minimum, maximum and maximum length of each column. `ToString()` gives a short text report. The new `CsvBehaviour.InvalidRowAction` set to `Skip` leaves out a line that fails to parse or a row with a field that fails to convert, instead of throwing; the default stays `Throw`. See [Read reports](REPORTS.md).

### Changed

- **A field that does not convert throws `CsvConversionException`** instead of the bare `FormatException` of the .NET parse method, in typed reading and in the data reader's getters, `GetValue` and indexers. It derives from `FormatException`, so `catch (FormatException)` still works. Code that checks the exact type (`e.GetType() == typeof(FormatException)`, `Assert.Throws<FormatException>`) or the message text must change: catch or assert `CsvConversionException` (or use `Assert.ThrowsAny<FormatException>`), and read `InnerException.Message` for the original message. A value out of range for its type is wrapped too; see Breaking.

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
