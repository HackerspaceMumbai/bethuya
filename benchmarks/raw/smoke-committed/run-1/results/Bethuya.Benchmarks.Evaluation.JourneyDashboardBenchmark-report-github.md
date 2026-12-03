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
| Method              | Size | Mean     | Error    | StdDev   | Min      | Max      | P50      | P95      | Allocated |
|-------------------- |----- |---------:|---------:|---------:|---------:|---------:|---------:|---------:|----------:|
| &#39;Journey dashboard&#39; | 100  | 14.42 ms | 3.373 ms | 0.876 ms | 13.59 ms | 15.90 ms | 14.22 ms | 15.59 ms |   1.04 MB |
