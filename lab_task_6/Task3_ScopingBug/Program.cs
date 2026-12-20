// ScopingBug.cs - Lab 6, Task 3: Data-Scoping Bug and Fixes
using System;
using System.Threading;
using System.Threading.Tasks;

string mode = args.Length > 0 ? args[0] : "bug";
int maxDegree = args.Length > 1 ? int.Parse(args[1]) : Environment.ProcessorCount;
const int N = 10000;

var input = new int[N];
var output = new int[N];

for (int i = 0; i < N; i++)
    input[i] = i + 1;

var options = new ParallelOptions { MaxDegreeOfParallelism = maxDegree };

if (mode == "bug")
{
    // Buggy: tmp is shared across threads
    int tmp = 0;
    Parallel.For(0, N, options, i =>
    {
        tmp = input[i] * 3;
        Thread.SpinWait(20);
        output[i] = tmp + 7;
    });
}
else if (mode == "threadlocal")
{
    // Fix 1: Thread-local state
    Parallel.For(0, N, options,
        () => 0,  // Thread-local init
        (i, state, tmp) =>
        {
            tmp = input[i] * 3;
            Thread.SpinWait(20);
            output[i] = tmp + 7;
            return tmp;
        },
        _ => { });  // Final (no-op)
}
else if (mode == "local")
{
    // Fix 2: Local variable inside lambda
    Parallel.For(0, N, options, i =>
    {
        int tmp = input[i] * 3;
        Thread.SpinWait(20);
        output[i] = tmp + 7;
    });
}

int wrong = 0;
for (int i = 0; i < N; i++)
{
    int expected = input[i] * 3 + 7;
    if (output[i] != expected)
        wrong++;
}

Console.WriteLine($"Mode={mode}, MaxDegree={maxDegree}, Wrong={wrong}");
