# CapriKit.Units.Generator

A source generator that generates the quantities in `CapriKit.Units` from `Quantities.toml`. It is only used by `CapriKit.Units`, which adds `Quantities.toml` as an `AdditionalFiles` item, and is not published as a package.

For each quantity it generates one file with:
- A `readonly record struct` that wraps a `float` in the base unit, for example `Length(float Meters)`, with constants for its name, dimension, unit and symbol.
- A property for each other unit, for example `length.Kilometers`, and an extension property on `float` to create the quantity from that unit, for example `2.5f.Kilometers`.
- Arithmetic and comparison operators, and the operators that follow from the definitions of derived quantities. `speed = length / time` gives `Length / Time`, `Length / Speed`, `Speed * Time` and `Time * Speed`.

## Quantities.toml

```toml
[length]                       # a base quantity
dimension = 'L'
unit = 'meter'
symbol = 'm'
# plural = 'meters'            # optional, defaults to the unit followed by an 's'
# description = '...'          # optional, added to the summary of the generated struct

[length.conversions]
si_prefixes = ['nano', 'giga'] # the smallest and the largest SI prefix, both included

[length.conversions.custom]    # factor: the number of base units in one of these units
foot = { plural = 'feet', symbol = 'ft', factor = 0.3048 }
# offset: optional, added after the factor: kelvin = celsius * 1 + 273.15
# degree_celsius = { plural = 'degrees Celsius', symbol = '°C', factor = 1, offset = 273.15 }

[speed]                        # a derived quantity: 'a * b', 'a / b' or '1 / b' of quantities defined above it
definition = 'length / time'
# unit = 'meter per second'    # optional, derived from the definition
# symbol = 'm/s'               # optional, derived from the definition
# relations = false            # optional, do not generate operators from the definition
```

Set `relations = false` on a quantity with the same definition as another quantity, such as becquerel and hertz, otherwise both claim the same operators. `1 / b` generates operators with a `float`: `1f / time` is a `Frequency` and `frequency * time` is a `float`.

Derived unit names follow the SI style: only the last unit before 'per' is plural, and `squared` and `cubed` follow the unit name except for lengths (`meter per second squared`, `square meter`). An SI prefix applies to the first unit and is raised to its power, so `SquareKilometers` is 10⁶ square meters.

Conversions never multiply by a negative power of ten, because `0.01f` is not exact, they divide by the positive power instead. Factors that a `float` cannot hold exactly are applied in `double`.

## Diagnostics

- `UG404`: `Quantities.toml` is missing, nothing is generated.
- `UG406`: `Quantities.toml` is not valid TOML or contains an unknown key, nothing is generated.
- `UG407`: a quantity is invalid, for example because its definition uses a quantity that is not defined above it. Nothing is generated.
