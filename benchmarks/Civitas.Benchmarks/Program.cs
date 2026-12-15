using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Civitas.Benchmarks;

if (args.Length >= 1 &&
    (args[0].Equals("--galaxy-report", StringComparison.OrdinalIgnoreCase) ||
     args[0].Equals("--galaxy-benchmark", StringComparison.OrdinalIgnoreCase)))
{
    return GalaxyPreloadVsOnDemandBenchmark.RunAndPrintReport();
}

Summary[] summaries = [.. BenchmarkSwitcher.FromAssembly(typeof(HexWorldBenchmarks).Assembly).Run(args)];

bool isInfoInvocation =
    (args.Length == 1 &&
     (args[0].Equals("--help", StringComparison.OrdinalIgnoreCase) ||
      args[0].Equals("-h", StringComparison.OrdinalIgnoreCase) ||
      args[0].Equals("-?", StringComparison.OrdinalIgnoreCase) ||
      args[0].Equals("--info", StringComparison.OrdinalIgnoreCase) ||
      args[0].Equals("--version", StringComparison.OrdinalIgnoreCase))) ||
    (args.Length is 1 or 2 && args[0].Equals("--list", StringComparison.OrdinalIgnoreCase));

if (isInfoInvocation)
{
    return 0;
}

if (summaries.Length == 0 ||
    summaries.Any(static summary =>
        summary.HasCriticalValidationErrors ||
        summary.Reports.IsDefaultOrEmpty ||
        summary.Reports.Any(static report => !report.Success)))
{
    Console.Error.WriteLine("BenchmarkDotNet run did not produce successful measurements for all requested benchmarks.");
    return 1;
}

return 0;
