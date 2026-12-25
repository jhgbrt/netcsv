# Release notes

Net.Code.Csv follows semantic versioning: a minor or patch version does not break code that compiles against an earlier version with the same major number.

## 7.1.0

Released 2026-12-25.

### Changed

- **Faster reading on .NET 10.** The package has a `net10.0` build next to `netstandard2.1`, with the same public API. It finds the delimiters, quotes and line breaks with vector instructions: in the benchmark, reading rows without converting them takes 40 to 50% less time than in 7.0.1. Files with an escape character other than the quote, and strict mode, are read as before.
- **Faster dates and times.** Values written exactly as `yyyy-MM-dd` (in cultures with the Gregorian calendar) or `hh:mm:ss` convert several times faster when the column has no format. The values are the same as before.

## 7.0.1

Released 2026-12-25.

### Changed

- **The repository moved.** `jhgbrt/netcsv` is now [co-creative/netcsv](https://github.com/co-creative/netcsv), one of the co-creative .NET libraries. GitHub redirects the old repository address. The package IDs `Net.Code.Csv` and `Net.Code.Csv.Tool` and the namespaces do not change.
- **The documentation site moved** to [co-creative.github.io/netcsv](https://co-creative.github.io/netcsv/), the playground with it. The packages' project, repository and release-notes links point there.
- **The site links to the other co-creative libraries**: the header leads to all co-creative projects, and the footer lists the libraries under their new names.

### New

- **`llms.txt` and `llms-full.txt`.** The site publishes an index of its pages for language models, and the Markdown of every page next to its HTML page.
- **[For agents](FOR_AGENTS.md).** A page for coding agents and the people who review their code: the call for each task, the rules to follow and the fix for each error.
- **A licence file.** The repository has the MIT licence the packages declare in a `LICENSE` file.

## 7.0.0

### Breaking

- **`CsvParserKind` and the `Parser` parameter of `CsvBehaviour` are removed.** They had no effect since 6.0: there is only one parser. `CsvBehaviour` is a positional record, so its constructor and `Deconstruct` lose the last parameter. Fix: remove the argument, such as `Parser: CsvParserKind.V2`, and the `CsvParserKind` value; deconstruct into four values instead of five.
- **A value out of range for its type is a conversion error.** A number too large or too small for its column type, such as `99999999999` for an `int`, now throws `CsvConversionException` (with `LineNumber`, `ColumnName`, `RawValue` and `TargetType`, and the `OverflowException` as `InnerException`) instead of a bare `OverflowException`, in typed reading, `AsEnumerable` and the data reader's getters. With `InvalidRowAction.Skip` its row is left out and recorded in the report with reason `Conversion`, instead of ending the read. Fix: catch `CsvConversionException` (or `FormatException`) where you caught `OverflowException`, and read `InnerException` to tell the two apart. `netcsv validate` reports such a value as a rejected row (exit code 1) instead of exit code 2, and the MCP tool `csv_validate` returns it in the result instead of an error.
- **Misplaced group separators are rejected.** `decimal`, `double` and `float` conversions (typed reading, schema columns, the data reader's getters, `GetValue` and indexers) accept the culture's group separator only between groups of digits of the culture's group sizes (`1,234,567.5` in the invariant culture, `1,00,000` in `hi-IN`). Before, .NET skipped a group separator anywhere, so a decimal comma read with the invariant culture (the default) gave a value ten or a hundred times too large without error: `12,5` became 125, `0,125` became 125. Such values now throw `CsvConversionException`, with a hint that names the decimal comma (or, for a number grouped in threes such as `100,000` read with a culture that groups 3 then 2 such as `hi-IN`, and the reverse, a hint that names both groupings); with `InvalidRowAction.Skip` the row is skipped and reported. A separator at the end of the digits (`1,234,`) or doubled (`1,,234`) is also rejected. **Migration:** read such files with the culture they were written in, such as `cultureInfo: new CultureInfo("nl-BE")` or a `CsvDialect` with that culture, or use `CsvInspector` to detect it. `1,234` still reads as 1234 in the invariant culture. See [Culture and numbers](OPTIONS.md#culture-and-numbers).

### Added

- **Inspecting an unknown file.** `CsvInspector.InspectFile`, `InspectStream` and `InspectString` read the start of the input and report the delimiter, header, encoding, decimal and group separators, date formats and column types, each with a confidence, plus the lines that do not fit. `ToString()` gives a short text report. See [Inspecting an unknown file](INSPECTING.md).
- **`CsvDialect`** holds a delimiter, quote, header setting, encoding and culture. Every `ReadCsv` method has a new overload that takes one as its first argument, such as `ReadCsv.FromString<T>(dialect, input)`, so a detected dialect can be read back directly.
- **`CsvConversionException`** says where a field failed to convert and how: `LineNumber`, `FieldNumber`, `ColumnName`, `RawValue`, `TargetType`, `Format` and `Culture`, with the original exception as `InnerException`. For a decimal comma read with a `.` culture, a day-first date read month-first, a yes/no word read as `bool`, and a value that holds several values split by another delimiter, its `Hint` names the likely cause. See [Errors](ERRORS.md#conversion-errors).
- **From inspection to a schema or a record.** `CsvInspection.ToSchema()` returns a `CsvSchema` with the detected types, nullability and date formats; `CsvInspection.ToCSharp(typeName, namespace)` returns the source of a C# record for the columns, with `[Column]` and `[CsvFormat]` where needed and `// check:` comments on uncertain choices. `CsvColumnProfile.FirstNonFittingLine` gives the line of the first value that does not fit a column's type. See [From inspection to a record](INSPECTING.md#from-inspection-to-a-record).
- **The `netcsv` command**, a .NET tool in the new package `Net.Code.Csv.Tool` (`dotnet tool install -g Net.Code.Csv.Tool`). `netcsv inspect <file>` prints the inspection report, or with `--json` a JSON object; `netcsv schema <file>` writes a JSON schema contract (`"netcsv-schema": 1`) with the dialect and the columns, or with `--csharp <TypeName>` a C# record. `--delimiter`, `--has-headers`, `--encoding` and `--max-rows` set values instead of detecting them. `netcsv validate <file> --schema <contract>` reads the whole file with the contract, skips the rows that do not fit and prints the read report, or with `--json` a JSON object; it exits with code 1 when rows were rejected or a column that is not nullable had empty values, so it can gate a pipeline step. Exit code 2 and one line on standard error when a command cannot run. See [The netcsv command](CLI.md).
- **`netcsv mcp`**, an MCP server over standard input and output in the same tool, for agents in hosts without a shell (Claude Desktop, IDE chat). Read-only tools: `csv_inspect`, `csv_schema` and `csv_validate` return the same JSON as the commands (the contract inline or as a file), `csv_preview` returns parsed rows with their line numbers (at most 100 per call). Files are read only under the folders given with `--root` (default: the working directory), after resolving `..` and links; every result is at most 32 KiB and keeps file text out of the server's own summary. See [The netcsv MCP server](MCP.md).
- **`netcsv schema` accepts `--json`**, which has no effect: the contract is JSON already. Agents pass `--json` to every command.
- **`IDataReader.GetLineNumber()`** gives the line where the current record of a reader created by `ReadCsv` starts, counted like `CsvConversionException.LineNumber`.
- **Read reports and skipping invalid rows.** Pass a `CsvReadReport` to the new `ReadCsv` overloads that take a dialect and a report, such as `ReadCsv.FromString<T>(dialect, input, report)`, and it counts the rows read and rejected, groups the rejections by reason and column with their first line numbers, and keeps the empty count, minimum, maximum and maximum length of each column. `ToString()` gives a short text report. The new `CsvBehaviour.InvalidRowAction` set to `Skip` leaves out a line that fails to parse or a row with a field that fails to convert, instead of throwing; the default stays `Throw`. With a schema, a data reader with a report or `Skip` converts each field once, in `Read()`, and its getters return the converted value. See [Read reports](REPORTS.md).
- **The playground**, a page on the documentation site that runs the library in the browser (Blazor WebAssembly): drop or open a CSV file, paste text or pick a sample, and see it as a sheet with the detected dialect and its confidences (each value can be changed), a type per column, line numbers, sorting and filters by typed value (text, ranges, booleans, empty, does not fit), the anomalies and rejected rows with their lines and hints, and the details of a cell. It exports the schema contract (the same JSON as `netcsv schema`), a C# record and the filtered rows as CSV, and copies a link to a sample or pasted text with the dialect changes. Files are never uploaded or put in a link. See [The playground](PLAYGROUND.md).

### Changed

- **A field that does not convert throws `CsvConversionException`** instead of the bare `FormatException` of the .NET parse method, in typed reading and in the data reader's getters, `GetValue` and indexers. It derives from `FormatException`, so `catch (FormatException)` still works. Code that checks the exact type (`e.GetType() == typeof(FormatException)`, `Assert.Throws<FormatException>`) or the message text must change: catch or assert `CsvConversionException` (or use `Assert.ThrowsAny<FormatException>`), and read `InnerException.Message` for the original message. A value out of range for its type is wrapped too; see Breaking.
- **Line numbers count the line breaks inside quoted fields.** `MalformedCsvException.LineNumber` (and `MissingFieldCsvException`), `CsvConversionException.LineNumber`, `GetLineNumber()`, the line numbers of a read report, the inspector's anomalies, `netcsv validate`, the MCP server's `csv_preview` and the playground give the line where the record starts, as an editor shows it. Before, a line break inside a quoted field did not count, so every record after one had a lower line number. `MalformedCsvException.ColumnNumber` is still the position from the start of the record.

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
