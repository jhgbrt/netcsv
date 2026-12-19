# The netcsv command

`netcsv` is a .NET tool that runs the library's [inspection](INSPECTING.md), [schema export](INSPECTING.md#from-inspection-to-a-record) and [read report](REPORTS.md) from a shell, without writing a program first. Its output is short enough to paste into a conversation, and `--json` gives the same information to scripts and agents.

## Install

You need the .NET 10 SDK or runtime.

```sh
dotnet tool install -g Net.Code.Csv.Tool
netcsv --version
```

To install it for one repository only, use a tool manifest: `dotnet new tool-manifest` once, then `dotnet tool install Net.Code.Csv.Tool` and run it as `dotnet netcsv`. The tool has the same version number as the Net.Code.Csv package it is built on.

## Commands

| Command | What it does |
| --- | --- |
| `netcsv inspect <file>` | Detects the dialect, column types and anomalies and prints a report. |
| `netcsv schema <file>` | Writes a JSON [schema contract](#the-schema-contract), or with `--csharp`, a C# record. |
| `netcsv validate <file> --schema <contract>` | Reads the whole file with a schema contract and reports the rows that do not fit. |
| `netcsv mcp [--root <folder>]` | Runs an MCP server for agents on standard input and output: see [The netcsv MCP server](MCP.md). |

`netcsv --help` and `netcsv <command> --help` list the options.

## inspect

`netcsv inspect` reads the start of the file (10 000 data lines at most) and prints the report of `CsvInspection.ToString()`. For a file `orders.csv` with the content `Id;Amount;Date`, `1;1.234,56;25/12/2026`, `2;;03/04/2026`:

```sh
netcsv inspect orders.csv
```

```text
rows       2 read, end of input reached
encoding   utf-8 (high)
delimiter  ';' (high)
header     yes (high)
numbers    decimal ',' group '.' (high)
columns    3
  Id      Int32; e.g. 1 | 2
  Amount  Decimal, 1 empty; e.g. 1.234,56
  Date    DateTime dd/MM/yyyy; e.g. 25/12/2026 | 03/04/2026
anomalies  none
```

[The report](INSPECTING.md#the-report) explains each line. With `--json`, the command prints one JSON object instead; its shape is described under [inspect --json](#inspect---json).

## schema

`netcsv schema` inspects the file in the same way and writes what it found as a schema contract: a JSON file that you can keep next to the data, in version control.

```sh
netcsv schema orders.csv --out orders.schema.json
```

```json
{
  "netcsv-schema": 1,
  "dialect": {
    "delimiter": ";",
    "quote": "\"",
    "escape": "\"",
    "comment": "#",
    "hasHeaders": true,
    "encoding": "utf-8",
    "decimalSeparator": ",",
    "groupSeparator": "."
  },
  "columns": [
    {
      "name": "Id",
      "type": "Int32",
      "nullable": false,
      "format": null
    },
    {
      "name": "Amount",
      "type": "Decimal",
      "nullable": true,
      "format": null
    },
    {
      "name": "Date",
      "type": "DateTime",
      "nullable": false,
      "format": "dd/MM/yyyy"
    }
  ]
}
```

Without `--out`, the contract goes to standard output. Review it before you commit it: inspection works from a sample, and a column that only had integers in the sample may hold decimals further on.

With `--csharp <TypeName>`, the command writes the source of a C# record instead, the same as `CsvInspection.ToCSharp`. `--namespace <name>` adds a file-scoped namespace.

```sh
netcsv schema orders.csv --csharp Order
```

```text
#nullable enable

using System;
using Net.Code.Csv;

public record Order(int Id, decimal? Amount, [property: CsvFormat("dd/MM/yyyy")] DateTime Date);

// Read with the inspected dialect: delimiter ';', header line, decimal separator ',', group separator '.', encoding utf-8.
```

`schema` has no `--json` option: the contract is JSON already.

## validate

`netcsv validate` reads the whole file with the dialect and the columns of a [schema contract](#the-schema-contract), leaves out the rows that do not fit, and prints a [read report](REPORTS.md). It is the check to run in a pipeline before the data is loaded: the exit code is 0 when the file fits the contract and 1 when it does not.

For a file `people.csv` with the content `Id,Name,Age,Joined`, `1,Jan,42,2024-03-01`, `2,Piet,abc,2024-05-17`, `3,Ann,,2025-01-09`, `4,Els,7`, `5,Tom,n/a,2026-13-01`, and a contract `people.schema.json` with `Id`, `Name`, `Age` (`Int32`, not nullable) and `Joined` (`DateTime`, format `yyyy-MM-dd`):

```sh
netcsv validate people.csv --schema people.schema.json
```

```text
rows read 2, rejected 3, end of input reached
rejections
  conversion error, column 'Age': 2 rows, lines 3, 6, value 'abc'
  missing field, column 'Joined': 1 row, line 5, value '4,Els,7'
columns
  Id      Int32, 2 non-empty, 0 empty, min 1, max 3
  Name    String, 2 non-empty, 0 empty, max length 3
  Age     Int32, 1 non-empty, 1 empty, min 42, max 42
  Joined  DateTime, 2 non-empty, 0 empty, min 2024-03-01, max 2025-01-09
empty values in columns that are not nullable
  column 'Age': 1 row
```

The exit code is 1. The report up to `columns` is the text of `CsvReadReport.ToString()`, explained under [Read reports](REPORTS.md): rejected rows are grouped by reason and column, each group with its count, its first five line numbers, the first value and, when the library recognises the cause, a hint. A row is counted under the first field that fails, so line 6, where both `Age` and `Joined` are wrong, counts once, for `Age`. The statistics cover the rows read, not the rejected ones.

The last section appears only when a column that is not `nullable` in the contract had empty values: those rows are read (as null), so they are not rejected, but the file does not fit the contract. The line numbers of those rows are not reported.

How the file is read:

- With the contract given with `--schema` (or `-s`) and its dialect; `--delimiter` and `--encoding` replace the contract's delimiter and encoding. The other values come from the contract only.
- With `InvalidRowAction.Skip` and the default `CsvBehaviour` otherwise: unquoted fields are trimmed, empty lines are skipped and a quote inside a quoted field is kept as text.
- Columns are matched to the header by name, so their order in the file does not matter and columns that are not in the contract are not checked. A contract column that is not in the header stops the command with exit code 2. Without a header line (`hasHeaders` false), columns are read by position.
- A value out of range for its type, such as `99999999999` for `Int32`, stops the command with exit code 2 and a message that names the column and the data row: the library does not skip such values yet.
- The file is streamed. Memory holds the current row, the column statistics and at most three rejection groups per column with five line numbers each, however long the file is.

With `--json`, the command prints one JSON object instead; its shape is described under [validate --json](#validate---json).

## Options

`inspect` and `schema` take the same options to set values instead of detecting them. A value given here is reported with confidence `given`. `validate` takes only `--delimiter` and `--encoding`, which replace the values of the contract; `--has-headers` and `--max-rows` are usage errors there.

| Option | Value | Default |
| --- | --- | --- |
| `--delimiter`, `-d` | One character, or `tab` | Detected from `,` `;` tab and <code>&#124;</code> |
| `--has-headers` | `true` or `false`; `--has-headers` alone means `true` | Detected |
| `--encoding` | An encoding name, such as `utf-8`, `utf-16` or `windows-1252` | Detected |
| `--max-rows` | The most data lines to sample, at least 1 | 10 000 |

Quote a delimiter that the shell treats as special: `-d ';'` or `-d '|'`.

## Exit codes and errors

| Code | Meaning |
| --- | --- |
| 0 | The command ran; for `validate`: the file fits the contract. |
| 1 | `validate` only: the command ran and the file does not fit the contract (rows were rejected, or a column that is not nullable had empty values). |
| 2 | The command could not run: a usage error, a missing or unreadable file, an invalid option value, an invalid contract, a header without a column of the contract, or (`validate`) a value out of range for its type. |

On exit code 2, standard output is empty and standard error has one line that starts with `netcsv:` and names the problem:

```sh
netcsv inspect missing.csv
```

```text
netcsv: File not found: 'missing.csv'.
```

`schema --out` writes the file only when the command succeeds.

## The schema contract

The contract describes how a file is written and what its columns hold. It maps one-to-one onto a `CsvDialect` and a `CsvSchema` built with `CsvSchemaBuilder`, so a program can read the file with exactly the settings in the contract.

| Property | Value |
| --- | --- |
| `netcsv-schema` | The format version: `1`. Required. A contract with another version is refused. |
| `dialect` | Required. How the file is written; see below. |
| `columns` | Required. The columns in file order; see below. |

Properties of `dialect`. A property that is left out takes the default of `CsvDialect`, shown in the last column.

| Property | Value | Default |
| --- | --- | --- |
| `delimiter` | One character | `","` |
| `quote` | One character, or `null` for no quoting | `"\""` |
| `escape` | One character: the escape of a quote inside a quoted field | `"\""` |
| `comment` | One character that starts a comment line, or `null` for none | `"#"` |
| `hasHeaders` | `true` when the first line holds the column names | `false` |
| `encoding` | An encoding name, or `null` to detect it when reading | `null` |
| `decimalSeparator` | The decimal separator of numbers | `"."` |
| `groupSeparator` | The group (thousands) separator of numbers; not the same as `decimalSeparator` | `","` |

Properties of each column:

| Property | Value | Default |
| --- | --- | --- |
| `name` | The column name, as in the header. Required. | |
| `type` | One of the type names below. Required. | |
| `nullable` | `true` when the column may be empty; an empty value is read as null | `false` |
| `format` | For `Boolean`: the true and false words, such as <code>yes&#124;no</code>. For `DateTime`, `DateTimeOffset` and `TimeSpan`: a .NET format string, such as `dd/MM/yyyy`. `null` for other types. | `null` |

The type names are `String`, `Boolean`, `Char`, `Byte`, `SByte`, `Int16`, `Int32`, `Int64`, `UInt16`, `UInt32`, `UInt64`, `Single`, `Double`, `Decimal`, `Guid`, `DateTime`, `DateTimeOffset` and `TimeSpan`. They are matched exactly: `int32` or `System.Int32` is refused. Inspection infers `Boolean`, `Int32`, `Int64`, `Decimal`, `Double`, `DateTime`, `Guid` and `String`; you can change a column to any type in the list.

A contract that is not valid is refused with a message that names the problem: an unknown version, a missing `dialect` or `columns`, an unknown property (such as a misspelt `nullabel`), a delimiter, quote, escape or comment of more than one character, equal decimal and group separators, an unknown encoding, an unknown type, or a format on a type that has none.

## inspect --json

`netcsv inspect --json` prints one JSON object. The property names and the values below are kept stable; new properties may be added in later versions.

```json
{
  "rowsSampled": 2,
  "reachedEnd": true,
  "estimatedRows": null,
  "dialect": {
    "delimiter": ";",
    "quote": "\"",
    "escape": "\"",
    "comment": "#",
    "hasHeaders": true,
    "encoding": "utf-8",
    "decimalSeparator": ",",
    "groupSeparator": "."
  },
  "confidence": {
    "encoding": "high",
    "delimiter": "high",
    "header": "high",
    "numberFormat": "high"
  },
  "ambiguousNumbers": [],
  "columns": [
    {
      "index": 0,
      "name": "Name",
      "type": "String",
      "nullable": false,
      "format": null,
      "formatConfidence": "high",
      "formatAlternatives": [],
      "emptyCount": 0,
      "nonFittingCount": 0,
      "firstNonFittingLine": null,
      "examples": [
        "Jan",
        "Piet"
      ]
    },
    {
      "index": 1,
      "name": "Amount",
      "type": "Decimal",
      "nullable": false,
      "format": null,
      "formatConfidence": "high",
      "formatAlternatives": [],
      "emptyCount": 0,
      "nonFittingCount": 0,
      "firstNonFittingLine": null,
      "examples": [
        "1.234,56",
        "12,00"
      ]
    }
  ],
  "anomalyCount": 0,
  "anomalies": []
}
```

This is the output for `Name;Amount`, `Jan;1.234,56`, `Piet;12,00`. The properties match those of `CsvInspection`:

| Property | Value |
| --- | --- |
| `rowsSampled` | The number of data lines read, without the header. |
| `reachedEnd` | Whether the sample reached the end of the file. |
| `estimatedRows` | When the sample did not reach the end: the number of data lines estimated from the file size; otherwise `null`. |
| `dialect` | The detected dialect, in the same form as the `dialect` of the [schema contract](#the-schema-contract). |
| `confidence` | How sure the inspector is about the `encoding`, `delimiter`, `header` and `numberFormat` (the separators): `low`, `medium`, `high`, or `given` for a value set with an option. |
| `ambiguousNumbers` | Values that fit both a `.` and a `,` decimal separator, when they are all the evidence there is. |
| `columns` | One object per column; see below. |
| `anomalyCount` | The number of anomalies found, including those not listed. |
| `anomalies` | The first 20 anomalies, by line; see below. |

Properties of each column: `index` (from 0), `name` (the header value, or `Column0`, `Column1` ... without a header), `type` (a [type name](#the-schema-contract)), `nullable` (empty values were seen), `format` (the date format, or `null`), `formatConfidence` and `formatAlternatives` (other formats the dates could have, when the confidence is `low`), `emptyCount`, `nonFittingCount` (values that do not fit `type`), `firstNonFittingLine` (the line of the first such value, or `null`) and `examples` (up to three distinct values).

Properties of each anomaly: `kind` (`fieldCount`, `malformedQuote` or `typeMismatch`), `lineNumber` (from 1), `columnIndex` and `columnName` (`null` when the whole line is concerned), `value` (the value concerned, or `null`) and `message`.

The JSON is UTF-8, indented with two spaces, with `\n` line breaks. Text from the file, such as column names and example values, is written as it is; only the characters that JSON requires are escaped.

## validate --json

`netcsv validate --json` prints one JSON object, with the same settings as `inspect --json`. The property names and the values below are kept stable; new properties may be added in later versions. For the `people.csv` example above:

```json
{
  "valid": false,
  "rowsRead": 2,
  "rowsRejected": 3,
  "completed": true,
  "rejections": [
    {
      "reason": "conversion",
      "column": "Age",
      "count": 2,
      "lines": [
        3,
        6
      ],
      "value": "abc",
      "hint": null
    },
    {
      "reason": "missingField",
      "column": "Joined",
      "count": 1,
      "lines": [
        5
      ],
      "value": "4,Els,7",
      "hint": null
    }
  ],
  "emptyValues": [
    {
      "column": "Age",
      "count": 1
    }
  ],
  "columns": [
    {
      "name": "Id",
      "type": "Int32",
      "nullable": false,
      "nonEmpty": 2,
      "empty": 0,
      "min": "1",
      "max": "3",
      "maxLength": null
    },
    {
      "name": "Name",
      "type": "String",
      "nullable": false,
      "nonEmpty": 2,
      "empty": 0,
      "min": null,
      "max": null,
      "maxLength": 3
    },
    {
      "name": "Age",
      "type": "Int32",
      "nullable": false,
      "nonEmpty": 1,
      "empty": 1,
      "min": "42",
      "max": "42",
      "maxLength": null
    },
    {
      "name": "Joined",
      "type": "DateTime",
      "nullable": false,
      "nonEmpty": 2,
      "empty": 0,
      "min": "2024-03-01",
      "max": "2025-01-09",
      "maxLength": null
    }
  ]
}
```

| Property | Value |
| --- | --- |
| `valid` | `true` when no row was rejected and no column that is not nullable had an empty value; then the exit code is 0, otherwise 1. |
| `rowsRead` | The number of data rows read, without the header and the rejected rows. |
| `rowsRejected` | The number of rows left out. |
| `completed` | Whether the read reached the end of the file. |
| `rejections` | One object per reason and column, in the order they were first seen; see below. |
| `emptyValues` | One object per column that is not `nullable` in the contract but had empty values: `column` and `count` (the number of rows). |
| `columns` | One object per column of the contract, in contract order; see below. |

Properties of each rejection: `reason` (`missingField`, `malformedQuote` or `conversion`), `column` (the column read, the first missing column, or the column where the parser stopped), `count`, `lines` (the first five line numbers, from 1), `value` (for the first row: the field that did not convert, or the line up to where the parser stopped; cut to 100 characters followed by `...`) and `hint` (a likely cause, or `null`).

Properties of each column: `name`, `type` (a [type name](#the-schema-contract)), `nullable` (as in the contract), `nonEmpty` and `empty` (the number of rows with and without a value), `min` and `max` (for numbers, dates and times: the smallest and largest value as a string in the invariant culture, dates as `yyyy-MM-dd` or `yyyy-MM-dd HH:mm:ss`; otherwise `null`) and `maxLength` (for `String` columns: the length of the longest value; otherwise `null`).

The file path is not part of the output, so the same file and contract give the same JSON wherever they are.
