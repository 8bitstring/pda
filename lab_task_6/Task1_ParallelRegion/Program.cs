// ParallelRegion.cs - Lab 6, Task 1: Thread IDs and Degree of Parallelism
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

int maxDegree = args.Length > 0 ? int.Parse(args[0]) : Environment.ProcessorCount;
const int Iterations = 10;

Console.WriteLine($"Processors: {Environment.ProcessorCount}");
Console.WriteLine($"Max degree of parallelism: {maxDegree}");

var threadIds = new ConcurrentDictionary<int, bool>();
var sw = Stopwatch.StartNew();

Parallel.For(0, Iterations, new ParallelOptions { MaxDegreeOfParallelism = maxDegree }, i =>
{
    int threadId = Thread.CurrentThread.ManagedThreadId;
    threadIds.TryAdd(threadId, true);
    Console.WriteLine($"Iteration {i} on thread {threadId}");
    Thread.Sleep(100);
});

sw.Stop();

Console.WriteLine($"\nDistinct threads used: {threadIds.Count}");
Console.WriteLine($"Elapsed: {sw.ElapsedMilliseconds} ms");
Console.WriteLine($"Predicted: {(Iterations * 100 + maxDegree - 1) / maxDegree} ms");
Console.WriteLine($"Thread IDs: {string.Join(", ", threadIds.Keys.OrderBy(x => x))}");
