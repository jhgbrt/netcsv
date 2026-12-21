# csv-playground Specification

## Purpose
TBD - created by archiving change add-playground. Update Purpose after archive.

## Requirements

### Requirement: Runs in the browser only
The playground SHALL read and process every file in the browser and SHALL NOT send file content to any server.

#### Scenario: No upload
- **WHEN** a file is opened
- **THEN** the browser makes no network request that carries its content

### Requirement: Open input
The playground SHALL open a CSV file by drag and drop or a file picker, SHALL accept pasted text, and SHALL offer the
sample files from the repository.

#### Scenario: Drop a file
- **WHEN** a semicolon-delimited file with a header row is dropped on the page
- **THEN** the sheet shows its header names as column headers and its rows below them

#### Scenario: Paste text
- **WHEN** the text `a,b\n1,2\n` is pasted
- **THEN** the sheet shows columns `a` and `b` and one row

#### Scenario: File too large
- **WHEN** a file larger than the size limit is opened
- **THEN** the playground loads the rows up to the limit and says that the rest is not shown

### Requirement: Inspection with overrides
The playground SHALL show the dialect detected by `CsvInspector` with the confidence of the delimiter, the header
setting, the encoding and the number format (the inspector does not detect the quote character), and SHALL read the
file again when the user changes the delimiter, quote, header setting, encoding or decimal separator.

#### Scenario: Low confidence shown
- **WHEN** the delimiter was chosen by a tie-break
- **THEN** its confidence is shown as medium

#### Scenario: Change the delimiter
- **WHEN** the user changes the delimiter from `,` to `;`
- **THEN** the sheet is rebuilt from the file with `;` and the column profiles are recomputed

### Requirement: Sheet
The sheet SHALL show a frozen header row, the line number of each row, the inferred type of each column, and SHALL
scroll through all loaded rows without rendering rows that are not visible.

#### Scenario: Line numbers
- **WHEN** the file has a header and a quoted field with a line break in row 2
- **THEN** the line number shown for each row equals the line number the library reports for it

#### Scenario: Large file scrolls
- **WHEN** a file with 500 000 rows is loaded
- **THEN** scrolling to the last row shows it without rendering the rows in between

### Requirement: Sort and filter
Each column SHALL sort by its typed value and SHALL have a filter that suits its type: text contains or equals, a range
for numbers and dates, true or false for booleans, and for every column "empty" and "does not fit the type". Filters
on several columns SHALL combine with AND.

#### Scenario: Sort numbers
- **WHEN** a Decimal column with values `9`, `10`, `2,5` (decimal comma, detected) is sorted ascending
- **THEN** the order is `2,5`, `9`, `10`

#### Scenario: Range filter
- **WHEN** a date column is filtered from 2024-01-01 to 2024-03-31
- **THEN** only rows with a date in that range remain, and the row count shows the filtered and the total count

#### Scenario: Does not fit
- **WHEN** the filter "does not fit the type" is set on an Int32 column
- **THEN** only rows whose value in that column does not convert to Int32 remain

### Requirement: Problems
The playground SHALL list the anomalies of the inspection and the rejected rows of a read with
`InvalidRowAction.Skip` and a `CsvReadReport`, each with its reason, column, line and hint, and SHALL scroll the sheet
to the line when one is selected.

#### Scenario: Jump to a problem
- **WHEN** the user selects a rejected row on line 1 204
- **THEN** the sheet scrolls to line 1 204 and highlights the cell that failed

### Requirement: Cell details
Selecting a cell SHALL show its raw text, its converted value, and the conversion error with its hint if it does not
convert.

#### Scenario: Cell that does not convert
- **WHEN** the user selects the cell `12,5` in a Decimal column read with decimal separator `.`
- **THEN** the details show the raw text, no value, and the hint about the decimal comma

### Requirement: Export
The playground SHALL export the schema contract as the same JSON that `netcsv schema` writes for the same file and
dialect, a C# record as `CsvInspection.ToCSharp` writes it, and the rows that pass the current filters as CSV.

#### Scenario: Contract equals the CLI
- **WHEN** the contract is exported for a file without overrides
- **THEN** it is byte-for-byte equal to the output of `netcsv schema` for that file

#### Scenario: Export filtered rows
- **WHEN** a filter leaves 12 of 100 rows and the user exports CSV
- **THEN** the file has the header and those 12 rows, in the current sort order, with the dialect the file is read with

### Requirement: Share links
The playground SHALL keep its state in the address: `?sample=<name>` for an unchanged sample, or the pasted text
deflated and base64url-encoded, plus every dialect override that differs from the detected value. It SHALL NOT put the
content of a dropped or opened file in the address, and SHALL ignore unknown or undecodable parameters.

#### Scenario: Copy a link to a sample with an override
- **WHEN** the user opens the sample `semicolon`, sets the decimal separator to `,` and copies the link
- **THEN** opening that link shows the same sample with the same override

#### Scenario: Dropped file
- **WHEN** a dropped file is open and the user copies the link
- **THEN** the link holds only the dialect overrides, and the page says that the file itself is not in the link

### Requirement: Site header
The playground SHALL show the documentation site's header: the same brand, tabs, project links, search and theme
toggle as the documentation pages, with the Playground tab marked as current. The header SHALL come from the site's
navigation (`docs/site.json`), so a change to the site's tabs reaches the playground without a change to the
playground. The site build SHALL fail when a published playground has no place for the header.

#### Scenario: Same menu as the documentation
- **WHEN** the site is built with the playground published under `playground/`
- **THEN** the playground's header lists the tabs of `docs/site.json` in their order, links them to the same pages as a documentation page does, and marks the Playground tab as current
- **AND** it has the GitHub and NuGet links, the search and the theme toggle of a documentation page

#### Scenario: A new tab
- **WHEN** a tab is added to `docs/site.json` and the site is built again
- **THEN** the playground shows the new tab, with no change to the playground

#### Scenario: Search and theme in the playground
- **WHEN** the reader presses `/` or chooses the theme toggle in the playground
- **THEN** the site's search opens, or the theme switches and is remembered for the documentation pages too

#### Scenario: No place for the header
- **WHEN** the published playground's page has no header block
- **THEN** the site build fails naming `playground/index.html`
