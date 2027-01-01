---
description: 'Syntax, constraints, and review guidance for C# 15 closed hierarchies.'
---

## Closed hierarchies

The `closed` modifier restricts direct derivation of a class to its declaring
assembly, allowing switches to account for known direct descendants. Use it
when the class is intentionally not an external extension point.

```csharp
using System;

State state = new Running();
string text = state switch
{
    Stopped => "stopped",
    Running => "running"
};
Console.WriteLine(text);

public closed record class State;
public sealed record class Stopped : State;
public sealed record class Running : State;
```

A closed class is implicitly abstract and cannot also be explicitly
`abstract`, `sealed`, or `static`. Closure is not transitive: mark intermediate
classes closed when deeper exhaustiveness is needed. Nullable inputs and
inaccessible or constrained descendants can require additional handling.
Review base classes used as fixed state models, but avoid closing a public
extension point: doing so or adding a descendant can break consumers.

Requires C# 15 and the compiler-required marker types for the target; verify
each target and consumer compiler. See [closed](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/closed)
and the [feature specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/closed-hierarchies).
