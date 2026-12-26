using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(PayeeMatch.Benchmarks.NameBenchmarks).Assembly).Run(args);
