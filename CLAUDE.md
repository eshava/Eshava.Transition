# Eshava.Transition — Repository Notes

Library that transforms text files into C# objects and back. Supported formats: **xml, json, csv,
edi**. Published as the NuGet package **`Eshava.Transition`**.

**Conventions:** documentation, code and commit messages are written in English. Line endings are
pinned through `.gitattributes` — anything that may run on Linux must be checked out with LF.

## Layout

Two projects: `Eshava.Transition` and `Eshava.Test.Transition` (MSTest with FluentAssertions).

## Rules

* **A new capability has to be considered for every format.** The common feature set — duplicate
  detection on import, culture-aware conversion, value translation, writing a converted value
  into a property — is expected to work across all four. Where a format cannot support
  something, note it in the README rather than leaving it silently missing.
* Supported property types differ per format: primitives, classes and enumerables of classes
  everywhere; enumerables of primitive types only in xml. Keep that table in the README accurate
  when extending the type handling.
* xml has two format-specific features to preserve: splitting the export per data record, and
  additional xml node attributes on the property configuration that are independent of the data
  record.

## Dependencies

None on the other Eshava packages, and none of them depends on this one. It stands alone in the
dependency graph and can be released without coordinating with anything else.
