# Units

> [!NOTE]
> This is a review of `source/CapriKit.Units/Example.cs`, written with Claude (Opus 5.5) on 2026-12-31.
> The remarks about UnitsNet come from the model's general knowledge. They were not checked against UnitsNet's current source.

## Context

We are working on `CapriKit.Units` (branch `feature/si-units`), a generated set of structs for SI quantities, each one a thin
wrapper around a `float`. Operator overloads should make conversions read naturally: `meters / seconds` gives a `Velocity`.
The goal is types that are as cheap and transparent as plain floats.

This project follows an older one, `C:\projects\csharp\SIUnitsQuantitiesAndConstants`. Its `TODO.md` has an earlier analysis
and a benchmark. [UnitsNet](https://github.com/angularsen/UnitsNet) is the established .NET library for this, but its setup
does not fit what we want.

`Example.cs` sketches the types we would generate:

- Quantities: `Length(Meters)` and `Time(...)`
- Units: `Meters(float)` and `Seconds(float)`
- A derived quantity: `Velocity(Length, Time)`
- C# 14 extension properties: `5f.Meters`

Open questions:

- Does this design give clear typed units and natural conversions?
- What problems are ahead that UnitsNet may have solved?
- Should `Velocity` store one float instead of two, and would that make it harder to construct or print?

## Conclusion

The core idea works, with two changes:

- Store each quantity as one float in SI base units.
- Generate the operators from dimension exponents.

`Velocity(Length, Time)` would break equality, so it should go.

## Velocity should hold one float

With two fields, record equality compares them one by one:

```csharp
new Velocity(10f.Meters, 2f.Seconds) == new Velocity(5f.Meters, 1f.Seconds) // false
```

Adding two velocities, comparing them or taking `Max` would all have to divide first anyway.

Building and printing a single float is easy:

- `ToString` uses a constant symbol: `$"{Value} m/s"`. It does not need the parts the value was made from.
- There are three ways to construct a velocity: `length / time`, `new Velocity(5)` or `5f.MetersPerSecond`.

```csharp
public readonly partial struct Velocity(float metersPerSecond)
{
    public const string Unit = "m/s";
    public float MetersPerSecond { get; } = metersPerSecond;
    public override string ToString() => $"{MetersPerSecond} {Unit}";
}

public readonly partial struct Length
{
    // An operator must be declared in one of its operand types, so (Length, Time) -> Velocity
    // cannot live in Velocity. The generator has to emit it into a Length or Time partial.
    public static Velocity operator /(Length l, Time t) => new(l.Meters / t.Seconds);
}
```

## Pick quantities or units, not both

`Example.cs` has three layers: `Length` → `Meters` → `float`. The `Meters` layer only pays off if one quantity can have
several unit types, such as `Length(Kilometers)`. But the field is typed `Meters`, so it cannot. Two consistent options:

1. **Quantity types, stored in SI base units** (suggested): `Length`, `Time`, `Velocity`. Other units exist only at the edges:
   `Length.FromKilometers(5)`, `length.Kilometers`, `5f.Kilometers`.
2. **Unit types only:** `Meters / Seconds → MetersPerSecond`. This is readable, but `Kilometers` would be a separate type, and
   every pair of units would need conversion operators.

Option 1 also removes the symbol clashes the old generator hit, such as `T` meaning both time and tesla. Symbols become plain
strings, not lookup keys.

## Small bugs in `Example.cs`

- `Time(Meters Value)` should be `Seconds`.
- `Velocity.Symbol = "v"` is the symbol for the quantity, not the unit. `Length.Symbol = "L"` is a dimension symbol, so the
  example mixes the two.
- `Equation` is built from type names ("Meters/Seconds"), not symbols ("m/s").
- `5.Meters` does not compile. An extension's receiver allows only identity, reference or boxing conversions, not
  `int → float`. Users would have to write `5f.Meters`, or the generator also emits extensions on `int`.

## Problems ahead, and how UnitsNet handles them

| Problem | Note |
|---|---|
| **Storage** | UnitsNet stores a `double` plus a unit enum. A value stays in the unit it was made in, and conversion happens when it is read. That makes each value 16 bytes and adds branches. Storing SI base values avoids both. |
| **Too many operators** | N quantities give N² pairs, so writing equations by hand does not scale. Give each quantity dimension exponents (velocity = m¹·s⁻¹) and generate every `*` and `/` whose result has a named type. UnitsNet declares these relations in its JSON unit definitions. |
| **Same dimensions, different meaning** | Torque and energy are both N·m. Frequency and becquerel are both 1/s. Angles in radians have no dimension, so `Angle / Time` looks like `Frequency`. Deriving operators from exponents needs a manual override list. |
| **Intermediate results** | C# cannot make up a type for `m³/s²` on the fly. Every intermediate result needs a named type, or the expression has to drop to `float`. F# units of measure do not have this problem. |
| **Operators that are easy to forget** | `+`, `-`, unary `-`, `<`, `>`, `* float`, `float *`, `Length / Length → float`, `float / Time → Frequency`. C# does not swap operands, so `Velocity * Time` and `Time * Velocity` are both needed. |
| **Generic math** | `IDivisionOperators<Length, Time, Velocity>` is fine. But `INumber<T>` assumes `T * T → T`, so the unit types can never implement it, and generic numeric code will not accept them. |
| **Temperature** | Celsius has an offset, so absolute temperatures and differences need separate types. UnitsNet has `Temperature` and `TemperatureDelta`. |
| **Mass** | The SI base unit is the kilogram, not the gram. This catches every prefix generator once. |
| **Equality** | Record equality makes `NaN == NaN` true, which is not how `float` behaves. A plain `readonly struct` with its own operators keeps normal float behaviour. |
| **Vectors** | This is the big one for a game engine. Most physics quantities are vectors: position, velocity, force. A scalar `Length` does not help with a `Vector3`. Either accept units only on scalars, or plan a `Velocity3` that wraps `Vector3` now. |
| **Cost** | The benchmark in the old project's `TODO.md` showed that inlined arithmetic is free. Calls that are not inlined cost a few ns, because Windows x64 passes small structs in integer registers. For SIMD, `MemoryMarshal.Cast<Length, float>` works. |
| **Formatting and parsing** | UnitsNet has `IFormattable`, culture handling, parsing and JSON. These can wait until they are needed. |

## Precision of lengths stored in metres

The gap between a value and the next representable value grows with the value itself. A `float` has 24 bits of
significand (about 7 decimal digits) and a `double` has 53 (about 16). Adding a length smaller than half the gap leaves the
value unchanged: with `float`, adding 1 nm has no effect from 3.125 cm (2⁻⁵ m) up, and with `double` from 16,777 km (2²⁴ m) up.
The gaps were measured with `MathF.BitIncrement` and `Math.BitIncrement`.

| Value | Gap (`float`) | Gap (`double`) |
|---|---|---|
| 1 m | 0.12 µm | 0.22 fm |
| 1 km | 61 µm | 0.11 pm |
| 10 km | 0.98 mm | 1.8 pm |
| 100 km | 7.8 mm | 15 pm |
| 1,000 km | 6.25 cm | 0.12 nm |
| 16,777 km (2²⁴ m) | 2 m | 3.7 nm |
| Earth's circumference (40,075 km) | 4 m | 7.5 nm |
| Earth to Sun (1.496 × 10¹¹ m) | 16 km | 31 µm |
| 1 light year (9.46 × 10¹⁵ m) | 1.07 × 10⁶ km | 2 m |
