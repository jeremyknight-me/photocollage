---
description: 'Syntax, constraints, and review guidance for C# 15 extension indexers.'
---

## Extension indexers

An indexer in an `extension` block adds indexed access without modifying the
receiver type. Use it for natural indexing semantics; a named method may be
clearer when access is surprising or expensive.

```csharp
using System;
using System.Collections.Generic;
using System.Linq;

IEnumerable<int> numbers = Enumerable.Range(1, 3);
Console.WriteLine(numbers[1]); // 2

public static class SequenceExtensions
{
    extension(IEnumerable<int> sequence)
    {
        public int this[int index] => sequence.ElementAt(index);
    }
}
```

Declare the block inside a non-generic static class with a named receiver.
Applicable instance indexers take precedence, and extension lookup depends on
scope and imports. Extension indexers cannot be captured in expression trees;
array and string element access does not use them. Review whether call sites
actually bind to the extension, and whether indexed access obscures enumeration
or other behavior. Requires C# 15 and APIs available on the target.

See [extension indexers](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/extension#extension-indexers)
and the [feature specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/extension-indexers).
