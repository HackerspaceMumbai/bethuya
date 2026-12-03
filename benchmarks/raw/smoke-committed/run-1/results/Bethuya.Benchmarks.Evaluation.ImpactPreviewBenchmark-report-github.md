```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26320.10022)
Intel Core Ultra 7 255H 2.00GHz, 1 CPU, 16 logical and 16 physical cores
.NET SDK 10.0.403
  [Host]     : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3
  eval-smoke : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Job=eval-smoke  OutlierMode=DontRemove  Concurrent=True  
Server=False  InvocationCount=1  IterationCount=5  
LaunchCount=1  UnrollFactor=1  WarmupCount=1  

```
| Method           | SelectedCount | Mean     | Error    | StdDev   | Min      | Max      | P50      | P95      | Allocated |
|----------------- |-------------- |---------:|---------:|---------:|---------:|---------:|---------:|---------:|----------:|
| &#39;Impact preview&#39; | 25            | 13.82 μs | 4.473 μs | 1.162 μs | 13.03 μs | 15.86 μs | 13.40 μs | 15.42 μs |   4.51 KB |
