# The playground

The [playground](https://co-creative.github.io/netcsv/playground/) opens a CSV file in your browser and shows what Net.Code.Csv makes of it: the dialect it detects, the type of each column, the rows that do not fit, and the schema contract or C# record you can take away. Nothing is installed and nothing is uploaded: the library runs in the page, in WebAssembly, and the file never leaves your machine.

## Open a file

- Drop a file anywhere on the page, or choose one with **Open file**.
- **Paste text** reads text you paste or type.
- The **Sample** list has a few files from this repository: `orders` (semicolons, decimal commas, Belgian dates and some rows that do not fit), the benchmark input, and two files in Windows code pages.

The playground reads at most 50 MB or 1 000 000 rows. Of a bigger file it shows the first part and says so.

## Check the dialect

The bar above the sheet shows what [`CsvInspector`](INSPECTING.md) detected: the delimiter, the header row, the encoding and the decimal separator, each with how sure it is (`high`, `medium`, `low`). The quote character is the default double quote. Change any of them and the file is read again with your choice, which is then marked `given`. **Use detected values** undoes your changes.

## Read the sheet

The sheet shows every loaded row with the line number the library reports for it (`GetLineNumber()`), and each column with its inferred type. It draws only the rows on screen, so a large file scrolls as fast as a small one.

- Click a column name to sort by its typed value: numbers as numbers and dates as dates, then the values that do not fit, then the empty cells. Click again for descending order, a third time for the file order.
- The row under the names holds a filter per column: contains or equals for text, a range for numbers and dates (type the bounds as in the file, or as `2.5` and `2024-01-31`), true or false for booleans, and for every column **Empty** and **Does not fit the type**. Filters on several columns all apply.
- Drag the edge of a column name to resize it.
- Select a cell to see its text, its converted value, and, when it does not convert, the library's error and [hint](ERRORS.md).

## Problems

**Problems** lists the anomalies the inspection found in its sample and the rows a full read rejects: the playground reads the file with the detected schema, `InvalidRowAction.Skip` and a [read report](REPORTS.md). Each problem has its line, column and reason; select it to go to the line.

## Export and share

**Export** gives:

- the schema contract, the same JSON as [`netcsv schema`](CLI.md), to check later files with `netcsv validate --schema`;
- a C# record as `CsvInspection.ToCSharp` writes it;
- the rows that pass the filters, in the current order, as CSV in the file's dialect.

**Copy link** copies an address that opens the same sample or pasted text with the same dialect changes. A file you opened is never put in a link, only your dialect changes: whoever opens the link opens the file themselves.
