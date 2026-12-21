# All pages

The Net.Code.Csv documentation, published at [co-creative.github.io/netcsv](https://co-creative.github.io/netcsv/). The Markdown files in this folder are the source of the site; `site.json` sets the order of the navigation.

## Get started

- [Overview](index.md)
- [Install](INSTALL.md): the NuGet package and the platforms it runs on.
- [Quickstart](QUICKSTART.md): read and write a small file.

## Guide

- [Reading with a data reader](READING.md): `IDataReader` over a file, stream or string.
- [Reading into your own types](TYPED_READING.md): records and classes, column names, formats and `null`.
- [Inspecting an unknown file](INSPECTING.md): detect the delimiter, header, encoding, formats and column types, and read the file back.
- [The netcsv command](CLI.md): inspect a file and write a schema contract or a C# record from the shell, with JSON output for scripts and agents.
- [The netcsv MCP server](MCP.md): the same inspection and schema export, plus a parsed preview, as read-only tools for agents in MCP hosts.
- [Writing](WRITING.md): files, streams, strings, appending and quoting.
- [Layout and behaviour](OPTIONS.md): every option, its default, and the strict and forgiving presets.
- [Schemas](SCHEMAS.md): typed values from the data reader.
- [Custom types](CUSTOM_TYPES.md): enums and your own types through `TypeConverter`.
- [Multiple result sets](MULTIPLE_RESULT_SETS.md): several tables in one file.
- [Errors](ERRORS.md): what is thrown when, and how to read past bad lines.
- [Read reports](REPORTS.md): rows read and rejected, column ranges, and skipping invalid rows.
- [The playground](PLAYGROUND.md): open a CSV file in the browser, check the detected dialect and types, sort and filter by typed values, see the rows that do not fit, and export a schema contract, a C# record or the filtered rows.

## Reference

- [Release notes](RELEASE_NOTES.md): what changed in each version.

## Design notes

The [design notes](design/README.md) record how the parser was rebuilt. They are historical and not kept in step with the code.
