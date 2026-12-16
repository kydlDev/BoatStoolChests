// Program.cs - the BenchmarkDotNet entry point of the benchmark suite.

using BenchmarkDotNet.Running;

namespace BoatStoolChests.Tests.Benchmarks;

/// Entry point. Pass the arguments on (filter, job): without them BenchmarkDotNet ignores the command line.
public static class Program
{
    public static void Main(string[] args)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
