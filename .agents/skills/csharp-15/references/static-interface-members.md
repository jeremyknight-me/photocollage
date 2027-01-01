---
description: 'Syntax, constraints, and review guidance for C# 15 static interface compatibility.'
---

## Non-virtual static interface members on older runtimes

C# 15 permits non-virtual static interface members even when the target
runtime lacks default interface implementation support. Use an interface-owned
helper when it naturally belongs to the contract; do not move unrelated
helpers or require implementation-specific dispatch.

```csharp
using System;

Console.WriteLine(IMeasurement.ToMeters(250)); // 2.5

public interface IMeasurement
{
    public static double ToMeters(double centimeters) => centimeters / 100;
}
```

Call the helper on the interface, not through an implementing type. Instance
default implementations, `static abstract` and `static virtual` members, and
protected interface accessibility still require runtime support. Review helper
placement and compatibility for each target; using C# 15 with a framework whose
associated language version is older is not supported by Microsoft, even if
the compiler accepts it. This change does not authorize changing build settings.
See [static interface members and runtime support](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/interface#static-interface-members-and-runtime-support)
and [language version configuration](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/configure-language-version).
