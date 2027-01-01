---
description: 'Syntax, constraints, and review guidance for C# 15 collection expression arguments.'
---

## Collection expression arguments

`with(...)` passes arguments to collection construction or a collection
builder. Use it when construction needs configuration such as a comparer;
prefer an existing initializer when it communicates the intent as clearly.

```csharp
using System;
using System.Collections.Generic;

HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase), "Ada", "ADA"];
Console.WriteLine(names.Count); // 1
```

The `with` element must be first. Arguments must match the applicable
constructor or builder; target types and construction paths have different
rules. Arguments of type `dynamic` aren't allowed. Preserve the existing
comparer, capacity, evaluation order, and resulting collection semantics when
refactoring. Review constructor-plus-initializer patterns for a meaningful
clarity benefit, not merely fewer characters.

Requires a C# 15 compiler and an appropriate collection API on each target.
See [collection expression arguments](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/operators/collection-expressions#collection-expression-arguments)
and the [feature specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/collection-expression-arguments).
