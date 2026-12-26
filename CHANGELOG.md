# Changelog

Notable changes per released version, newest first. Versions before 1.1.13 are not documented here —
the Git history is the source for those.

## 1.1.13

### Fixed

* **The csv import reads quoted values according to RFC 4180.** With `HasSurroundingQuotationMarksCSV`
  a row was cut at every quotation mark, which only worked while every value of the file was quoted and
  none contained a quotation mark. Everything else came out wrong, mostly **without an error**. Read
  correctly now:
    * quoted and unquoted values mixed, as spreadsheet programs write them — `1;"10,00";A` shifted the
      columns or left the separator in the value,
    * empty values without quotation marks between quoted ones,
    * doubled quotation marks inside a value — the value was cut and the next one lost,
    * line breaks inside a value — one record became two,
    * white space between a quotation mark and the separator.
* **Empty rows no longer break the import of a quoted file.** A line break at the end of the file was
  enough for an `InvalidOperationException`. Empty rows are left out.
* **An empty value at the start or the end of a tab separated row is kept.** The tab was trimmed as
  white space, so the values of such a row moved one column to the left. This happened with and without
  quotation marks.
* **The csv export doubles quotation marks inside a value**, column names included, when
  `HasSurroundingQuotationMarksCSV` is set. They were written as they are, which no csv reader can tell
  from the end of the value.

### Changed

* **A quotation mark that is never closed throws a `FormatException`** naming the line it was opened in.
  There is no way to tell where such a value ends, and the rest of the file would become part of it.
