---
name: csharp-15
description: 'Apply and review stable C# 15 features when writing, refactoring, or evaluating code that uses them, or assessing C# 15 and .NET 11 compatibility.'
---

# C# 15 Features Skill

## Check compatibility

Determine the effective language version for each affected project,
configuration, and target before using or proposing C# 15 syntax. Inspect the
selected SDK and compiler, `global.json`, project and imported MSBuild
properties, conditional `LangVersion` values, and build overrides. When needed,
use `#error version` in a temporary compilation of the affected project, using
the same SDK, configuration, target framework, and build overrides, to report
the selected version. The target framework alone does not establish the
effective language version.

Check feature-specific runtime and library requirements as well. Microsoft
does not support using a language version newer than the version associated with
the target framework; compilation alone does not establish support. If
compatibility is unconfirmed, use existing compatible syntax and state the
uncertainty rather than imply compatibility is confirmed.

## Select features

- **[Collection expression arguments](references/collection-expression-arguments.md):**
  Pass a needed constructor or factory argument, such as a comparer or capacity,
  while constructing a collection.
- **[Union types](references/union-types.md):** Model fixed alternatives that
  do not share meaningful inherited behavior, such as success/error outcomes;
  consider them for loosely typed alternatives or repeated type switches.
- **[Closed hierarchies](references/closed-hierarchies.md):** Restrict direct
  subclasses to the defining assembly when cases share class behavior, the
  hierarchy is intentionally closed, and exhaustive handling helps.
- **[Extension indexers](references/extension-indexers.md):** Add intuitive
  indexed access to a type that cannot or should not be modified.
- **[Labeled `break` and `continue`](references/labeled-break-continue.md):**
  Target an enclosing loop or switch from nested control flow when an ordinary
  `break` or `continue` would exit only an inner construct; consider them when
  they replace a flag or `goto` more clearly.
- **[Non-virtual static interface members on older runtimes](references/static-interface-members.md):**
  Use an interface-owned, non-virtual static helper when it belongs to the
  contract; this feature also supports runtimes without default interface
  implementation support. This does not cover `static abstract` or
  `static virtual` members.

## Write, refactor, and review

For each listed feature you use, review, or propose, read its linked reference
above. Verify uncertain syntax, semantics, restrictions, or compatibility
against the current Microsoft documentation linked there; do not infer them
from earlier language versions.

Prefer the simplest expression of intent. In reviews, identify the specific
opportunity and its benefit. Distinguish optional modernization from correctness,
performance, compatibility, or maintainability issues, and consider public API
and behavioral changes.

## Guardrails

- Use only the stable features below; preview features are outside this skill's
  scope.
- Do not change the target framework, language version, or preview settings
  unless explicitly requested.
- Preserve project conventions and behavior. Modernize only for a concrete
  clarity, maintainability, type-safety, compatibility, or control-flow benefit,
  not merely for newer syntax.
