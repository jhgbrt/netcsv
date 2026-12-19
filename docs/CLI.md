# The netcsv command

`netcsv` is a .NET tool that runs the library's [inspection](INSPECTING.md) and [schema export](INSPECTING.md#from-inspection-to-a-record) from a shell, without writing a program first. Its output is short enough to paste into a conversation, and `--json` gives the same information to scripts and agents.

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
| `netcsv validate <file> --schema <contract>` | Not available yet: see [validate](#validate). |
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

<!-- validate: documented when the command is added (add-netcsv-cli, task 3.3). -->

`netcsv validate <file> --schema <contract>` will read a whole file with a schema contract, report the rows that do not fit, and exit with code 1 when it rejected any. It is not in this version of the tool yet.

## Options

`inspect` and `schema` take the same options to set values instead of detecting them. A value given here is reported with confidence `given`.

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
| 0 | The command ran. |
| 1 | The command ran and rejected rows (`validate` only). |
| 2 | The command could not run: a usage error, a missing or unreadable file, an invalid option value or an invalid contract. |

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
