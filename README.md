# Sprog
![Nuget](https://img.shields.io/nuget/v/wivuu.sprog.svg)
![Tests](https://github.com/wivuu/Wivuu.Sprog/actions/workflows/actions-ci.yml/badge.svg
)

Sprog (Danish for 'Language') cross-platform string parsing library written for C# 7+ and .NET Core.

## Usage

Parsing a simple identifier

```C#
Parser TakeIdentifier(string input, out string _id) =>
    new Parser(input)
        .Skip(IsWhiteSpace)
        .Take(IsLetter, out char first)
        .Take(IsLetterOrDigit, out string rest)
        .Skip(IsWhiteSpace)
        .Let(_id = Concat(first, rest));

TakeIdentifier(" abc123  ", out var id);
Assert.AreEqual("abc123", id);
```

More examples:

- [Naive XML parser](./Tests/TestXml.cs)
- [JSON parser](./Tests/TestJson.cs)
- [Streaming CSV reader](./Tests/TestCsv.cs)

## NetWasm

Applications compiled with [NetWasm](https://github.com/zion-sati/NetWasm) 0.15 or newer target
`net10.0-netwasm` and use the package's `net10.0` build. NetWasm 0.15 deprecates the `netwasm0.1`
target framework, and Sprog 0.6.0 is the last release with a `netwasm0.1` build, for applications
that still target it.

## Performance
Preliminary results are promising, with performance over 40x faster than [Sprache](https://github.com/sprache/Sprache/) in a naive XML parsing benchmark, using far less memory and GC usage thanks to `Sprog`s reliance on the stack rather than heap allocation.

```
BenchmarkDotNet v0.15.8, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M2 Pro, 1 CPU, 10 logical and 10 physical cores
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), Arm64 RyuJIT armv8.0-a
```

### Identifier

| Method               | Mean      | Error    | StdDev   | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|--------------------- |----------:|---------:|---------:|------:|--------:|-------:|-------:|----------:|------------:|
| SprogSimple          |  36.40 ns | 0.202 ns | 0.179 ns |  1.00 |    0.01 | 0.0048 |      - |      40 B |        1.00 |
| RegexSimple          | 105.13 ns | 2.071 ns | 2.127 ns |  2.89 |    0.06 | 0.0507 |      - |     424 B |       10.60 |
| RegexSourceGenerator |  94.77 ns | 1.580 ns | 1.478 ns |  2.60 |    0.04 | 0.0507 |      - |     424 B |       10.60 |
| SpracheSimple        | 764.57 ns | 3.255 ns | 2.541 ns | 21.00 |    0.12 | 0.6647 | 0.0029 |    5560 B |      139.00 |


### XML

| Method     | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0    | Gen1   | Allocated | Alloc Ratio |
|----------- |----------:|----------:|----------:|------:|--------:|--------:|-------:|----------:|------------:|
| SprogXml   |  1.133 μs | 0.0055 μs | 0.0051 μs |  1.00 |    0.01 |  0.2861 | 0.0019 |   2.35 KB |        1.00 |
| SpracheXml | 47.428 μs | 0.2005 μs | 0.1777 μs | 41.86 |    0.24 | 34.8511 | 1.0986 | 284.82 KB |      121.12 |


### JSON

| Method         | Mean     | Error     | StdDev    | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|--------------- |---------:|----------:|----------:|------:|-------:|-------:|----------:|------------:|
| SprogJson      | 2.983 μs | 0.0096 μs | 0.0085 μs |  1.00 | 0.6523 | 0.0076 |   5.34 KB |        1.00 |
| SystemTextJson | 3.349 μs | 0.0102 μs | 0.0096 μs |  1.12 | 0.1793 |      - |   1.49 KB |        0.28 |
| NewtonsoftJson | 5.642 μs | 0.0294 μs | 0.0260 μs |  1.89 | 1.6556 | 0.0610 |  13.56 KB |        2.54 |


### CSV

Reading 1,000 records of 5 fields with the [example reader](Tests/TestCsv.cs), with and without quoted fields. Measured later than the others, on .NET 10.0.14. [CsvHelper](https://github.com/JoshClose/CsvHelper) and [Sep](https://github.com/nietras/Sep) are dedicated CSV readers that use SIMD, and are 1.2 to 1.6 times faster.

The reader finds the end of each field with `TakeUntil`, which stops at a character or at any in a `SearchValues<char>`. It searches many characters at once, so prefer it to `Take(predicate)` when you know the characters to stop at.

| Method       | Quoted | Mean      | Error    | StdDev   | Ratio | Gen0    | Gen1   | Allocated | Alloc Ratio |
|------------- |------- |----------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| SprogCsv     | False  | 113.85 μs | 0.214 μs | 0.178 μs |  1.00 | 28.9307 | 0.2441 | 236.53 KB |        1.00 |
| CsvHelperCsv | False  |  91.91 μs | 0.211 μs | 0.197 μs |  0.81 | 28.4424 |      - | 232.41 KB |        0.98 |
| SepCsv       | False  |  71.59 μs | 0.328 μs | 0.306 μs |  0.63 | 28.3203 |      - | 232.09 KB |        0.98 |
|              |        |           |          |          |       |         |        |           |             |
| SprogCsv     | True   | 184.91 μs | 0.389 μs | 0.364 μs |  1.00 | 69.8242 | 0.4883 | 570.79 KB |        1.00 |
| CsvHelperCsv | True   | 131.29 μs | 0.703 μs | 0.657 μs |  0.71 | 29.5410 |      - | 241.35 KB |        0.42 |
| SepCsv       | True   | 112.55 μs | 0.807 μs | 0.755 μs |  0.61 | 29.4189 |      - | 240.76 KB |        0.42 |


## Roadmap
- Improved samples and documentation
- More test coverage
