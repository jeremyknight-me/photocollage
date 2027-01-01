---
description: 'Syntax, constraints, and review guidance for C# 15 union types.'
---

# Union types

A `union` declares a value that can hold one of a fixed set of case types,
with implicit case conversions and case-aware pattern matching. Use it for
genuine alternatives such as a result or error; avoid replacing an extensible
contract or a stable public representation without considering consumers.

```csharp
using System;

Outcome result = new Success("saved");
string message = result switch
{
    Success success => success.Message,
    Failure failure => failure.Message,
    null => "no result"
};
Console.WriteLine(message);

public record Success(string Message);
public record Failure(string Message);
public union Outcome(Success, Failure);
```

Type patterns test the contents; untyped property patterns, `var`, and discard
patterns operate on the union itself. A generated union is a struct whose
default value has null contents, even if its cases are non-nullable; handle
that possibility when it can reach a switch. A discard arm hides missing-case
warnings when cases are added.

A compiler-generated union always stores its contents in an `object?`.
Converting a value-type case boxes it; matching that case reads and unboxes it.
Reference-type cases don't incur this boxing. Avoid generated unions with
value-type cases on hot or allocation-sensitive paths. A custom union can store
cases in typed fields and use the non-boxing access pattern below; reading its
`Value` property for a value-type case can still box.

## Custom union types

Any class or struct can be a custom union when it has the
`System.Runtime.CompilerServices.Union` attribute, a public constructor for
each case type (one by-value or `in` parameter), and a public `object?` or
`object` `Value` property. The compiler uses these members for implicit case
conversions, pattern matching, and exhaustiveness checks. Choose a class when
reference semantics or inheritance are needed; a class alone doesn't avoid
boxing if value-type cases are stored through `Value`.

Keep the custom union sound: `Value` must be `null` or a value of one of its
case types, including for a default struct value. Constructing it from a case
must preserve that case in `Value`, and any access helpers must agree with
`Value`.

When creation needs private constructors or factory logic, a union can contain
and implement a public nested `IUnionMembers` provider interface. The provider
declares a static `Create` method for each case, with one parameter and a return
type identity-convertible to the union, plus the `Value` property. The compiler
discovers union members on the provider, not on the union type itself. It can
also declare the non-boxing access members below.

## Non-boxing access pattern

A custom union can implement a public `TryGetValue(out T)` method for each case
type and a public `HasValue` property. For type patterns such as `value is T`,
the compiler calls the corresponding `TryGetValue`; for null patterns such as
`value is null`, it calls `HasValue`. These members are independently optional:
without one, the compiler checks `Value` for that pattern. `TryGetValue` must
report a case only when `Value` contains a non-null value of that type, and
`HasValue` must agree with whether `Value` is non-null. Each `TryGetValue`
returns `bool` and has an `out` parameter identity-convertible to its case type
(or to the underlying value type for a nullable value-type case).

With typed storage, `TryGetValue` lets pattern matching access value-type cases
without boxing. The `Value` property remains `object`-typed, so accessing it
for a value-type case can still box. Implementing these members incorrectly
can make pattern matching disagree with `Value`; follow the required signatures
and behavior in the [official union reference](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union#non-boxing-access-pattern).

For example, this custom union stores each case in a typed field. Type patterns
use `TryGetValue` without boxing; direct access to `Value` still boxes:

```csharp
[System.Runtime.CompilerServices.Union]
public readonly struct IntOrBool : System.Runtime.CompilerServices.IUnion
{
    private readonly byte _tag;
    private readonly int _intValue;
    private readonly bool _boolValue;

    public IntOrBool(int value)
    {
        _tag = 1;
        _intValue = value;
        _boolValue = default;
    }

    public IntOrBool(bool value)
    {
        _tag = 2;
        _intValue = default;
        _boolValue = value;
    }

    public object? Value => _tag switch
    {
        1 => _intValue,
        2 => _boolValue,
        _ => null
    };

    public bool HasValue => _tag != 0;

    public bool TryGetValue(out int value)
    {
        value = _intValue;
        return _tag == 1;
    }

    public bool TryGetValue(out bool value)
    {
        value = _boolValue;
        return _tag == 2;
    }
}
```

Review loosely typed alternatives and repeated type switches for clearer
modeling, but check conversion ambiguity, null behavior, serialization and API
compatibility before changing them. Union support requires C# 15 and the
relevant `UnionAttribute` and `IUnion` library types, supplied by .NET 11;
verify dependencies for every target. See the [union reference](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union)
and [feature specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/unions).

## Choose a representation

Use an `enum` for a finite set of states without case-specific payloads. Use a
union for fixed alternative types without meaningful shared inheritance. Prefer
a closed hierarchy when cases share behavior through a base class. Use an open
abstract or interface hierarchy when consumers must add cases outside the
assembly. For value-type cases on allocation-sensitive paths, consider a
custom union with typed storage and the non-boxing access pattern, or a plain
tagged struct when compiler union behavior isn't needed.

## `System.Text.Json` on .NET 11+

The serializer writes the active case directly, without a wrapper or
discriminator. By default, deserialization selects a case by JSON token kind;
cases with overlapping JSON shapes can be ambiguous. Configure and test a
classifier when needed. If consumers require a stable type discriminator,
define and test an explicit JSON contract rather than assuming union
serialization provides one. See [union serialization](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/union-types).
