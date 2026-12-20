// ParallelSections.cs - Lab 6, Task 4: Independent Operations with Parallel.Invoke
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

int maxDegree = args.Length > 0 ? int.Parse(args[0]) : Environment.ProcessorCount;

long resultA = 0, resultB = 0, resultC = 0;
int threadA = 0, threadB = 0, threadC = 0;

void ActionA()
{
    threadA = Thread.CurrentThread.ManagedThreadId;
    long sum = 0;
    for (long i = 0; i < 100_000_000; i++)
        sum += i;
    resultA = sum;
}

void ActionB()
{
    threadB = Thread.CurrentThread.ManagedThreadId;
    long sum = 0;
    for (long i = 0; i < 150_000_000; i++)
        sum += i;
    resultB = sum;
}

void ActionC()
{
    threadC = Thread.CurrentThread.ManagedThreadId;
    long sum = 0;
    for (long i = 0; i < 200_000_000; i++)
        sum += i;
    resultC = sum;
}

Console.WriteLine($"MaxDegree={maxDegree}");

var sw = Stopwatch.StartNew();
Parallel.Invoke(
    new ParallelOptions { MaxDegreeOfParallelism = maxDegree },
    ActionA, ActionB, ActionC
);
sw.Stop();

Console.WriteLine($"Wall time: {sw.Elapsed.TotalSeconds:F2} s");
Console.WriteLine($"Thread A={threadA}, B={threadB}, C={threadC}");
Console.WriteLine($"Result A={resultA}, B={resultB}, C={resultC}");

// Verification
bool match = (resultA == 4999999950000000L && 
              resultB == 11249999925000000L && 
              resultC == 19999999900000000L);
Console.WriteLine($"Results match: {match}");
