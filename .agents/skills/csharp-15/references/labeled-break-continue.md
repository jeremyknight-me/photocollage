---
description: 'Syntax, constraints, and review guidance for C# 15 labeled break and continue.'
---

## Labeled `break` and `continue`

These statements name an enclosing construct, making nested control flow
explicit. Use them to replace a flag or `goto` when the target and behavior
become clearer; keep ordinary jumps when they already express the intent.

```csharp
using System;

int found = -1;
outer: for (int row = 0; row < 3; row++)
{
    for (int column = 0; column < 3; column++)
    {
        if (row == 0 && column == 0) continue outer;
        if (row == 1) { found = row; break outer; }
    }
}
Console.WriteLine(found); // 1
```

Place the label directly on the enclosing loop or switch. `break` can target a
loop or switch; `continue` can target only a loop. A jump cannot exit a
`finally` block. Check that the replacement preserves statements skipped,
iteration behavior, and cleanup. Requires C# 15; verify the compiler for each
target. See [jump statements](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/jump-statements)
and the [feature specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/labeled-break-continue).
