---
title: Net.Code.Csv
layout: home
description: A CSV reader and writer for .NET. Read into an IDataReader or straight into your own types, and write them back.
---

<div class="home">
<section class="hero">
<div class="wrap">
<div>
<span class="badge"><b>{{version}}</b> · .NET Standard 2.1 · MIT</span>
<h1>CSV for .NET, <em>without surprises</em>.</h1>
<p>Read a CSV file into records or classes in one call, or step through it with an <code>IDataReader</code>. Write a list of objects back as CSV. Quotes, embedded delimiters and line breaks, missing fields and odd encodings are handled the same way every time, and you choose what happens when the input breaks the rules.</p>
<div class="actions">
<a class="button primary large" href="QUICKSTART.html">Get started</a>
<a class="button large" href="INSTALL.html">Install</a>
<a class="button large" href="playground/" title="Open a CSV file in your browser and see what the library makes of it">Try the playground</a>
</div>
<div class="install code-block"><code>dotnet add package Net.Code.Csv</code><button type="button" class="copy" aria-label="Copy command">Copy</button></div>
</div>
<div>

```csharp
using Net.Code.Csv;

var csv = """
    Name,BirthDate,IsActive
    "Doe, Jane",19750315,no
    John,19800514,yes
    """;

foreach (var person in ReadCsv.FromString<Person>(csv, hasHeaders: true))
{
    Console.WriteLine($"{person.Name} {person.BirthDate:yyyy-MM-dd} {person.IsActive}");
}

record Person(
    string Name,
    [CsvFormat("yyyyMMdd")] DateTime BirthDate,
    [CsvFormat("yes|no")] bool IsActive);
```

</div>
</div>
</section>

<section>
<div class="wrap">
<h2>Pick your way in</h2>
<p class="lead">The library has two entry points: <code>ReadCsv</code> and <code>WriteCsv</code>. Every option is an optional parameter with a sensible default.</p>
<div class="cards">
<a class="card" href="TYPED_READING.html"><span class="eyebrow">Most common</span><h3>Read into your types</h3><p>Map each line to a record or class by column name, with formats for dates and booleans.</p><span class="more">Read typed records →</span></a>
<a class="card" href="READING.html"><span class="eyebrow">Field by field</span><h3>Use a data reader</h3><p>An <code>IDataReader</code> over a file, stream or string, for code that already works with ADO.NET.</p><span class="more">Use the data reader →</span></a>
<a class="card" href="WRITING.html"><span class="eyebrow">The other way</span><h3>Write CSV</h3><p>Write any sequence of objects to a file, a stream or a string, with or without a header line.</p><span class="more">Write CSV →</span></a>
<a class="card" href="OPTIONS.html"><span class="eyebrow">Real-world files</span><h3>Layout and behaviour</h3><p>Delimiters, quotes, comments, trimming, missing fields and empty lines, and the strict and forgiving presets.</p><span class="more">See the options →</span></a>
</div>
</div>
</section>

<section class="band">
<div class="wrap split">
<div>
<h2>Read it, change it, write it back</h2>
<p class="lead">The same type describes both directions. Attributes that change how a value is read change how it is written.</p>
<p>Fields are quoted only when they need to be: when they contain the delimiter, a quote or a line break.</p>
</div>
<div>

```csharp
using Net.Code.Csv;

var people = new[]
{
    new Person("Doe, Jane", new DateTime(1975, 3, 15), false),
    new Person("John", new DateTime(1980, 5, 14), true),
};

Console.Write(WriteCsv.ToString(people, hasHeaders: true));

record Person(
    string Name,
    [CsvFormat("yyyyMMdd")] DateTime BirthDate,
    [CsvFormat("yes|no")] bool IsActive);
```

</div>
</div>
</section>
</div>
