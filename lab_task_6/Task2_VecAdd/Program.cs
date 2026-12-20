// VecAdd.cs - Lab 6, Task 2: Vector Addition with Parallel.ForEach
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Tasks;

int maxDegree = args.Length > 0 ? int.Parse(args[0]) : Environment.ProcessorCount;
const int N = 5_000_000;
const int Passes = 20;

var a = new float[N];
var b = new float[N];
var c = new float[N];

for (int i = 0; i < N; i++)
{
    a[i] = i * 0.5f;
    b[i] = (N - i) * 0.25f;
}

void VecAdd()
{
    var options = new ParallelOptions { MaxDegreeOfParallelism = maxDegree };
    Parallel.ForEach(Partitioner.Create(0, N), options, range =>
    {
        for (int i = range.Item1; i < range.Item2; i++)
            c[i] = a[i] + b[i];
    });
}

var sw = Stopwatch.StartNew();
for (int pass = 0; pass < Passes; pass++)
    VecAdd();
sw.Stop();

bool correct = true;
for (int i = 0; i < N; i++)
{
    float expected = a[i] + b[i];
    if (Math.Abs(c[i] - expected) > 1e-5f) { correct = false; break; }
}

Console.WriteLine($"MaxDegree={maxDegree}, Time={sw.ElapsedMilliseconds} ms, Correct={correct}");
