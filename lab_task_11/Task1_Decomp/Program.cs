// Decomp.cs - Lab 11, Task 1: Data-Parallel vs Task-Parallel Decomposition
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Tasks;

int threads = args.Length > 0 ? int.Parse(args[0]) : Environment.ProcessorCount;
const int N = 10_000_000;

var data = new float[N];
var random = new Random(42);
for (int i = 0; i < N; i++)
    data[i] = (float)random.NextDouble() * 100.0f;

Console.WriteLine($"Cores: {Environment.ProcessorCount}, Threads: {threads}, N: {N}");

// Sequential reference
var sw = Stopwatch.StartNew();
float seqSum = 0, seqMin = float.MaxValue, seqMax = float.MinValue;
for (int i = 0; i < N; i++)
{
    seqSum += data[i];
    if (data[i] < seqMin) seqMin = data[i];
    if (data[i] > seqMax) seqMax = data[i];
}
double seqMs = sw.Elapsed.TotalMilliseconds;

Console.WriteLine($"[sequential] {seqMs:F2} ms, sum={seqSum:F2}, min={seqMin:F2}, max={seqMax:F2}");

// Data-Parallel version with thread-local state
sw.Restart();
float dpSum = 0, dpMin = float.MaxValue, dpMax = float.MinValue;
object lockObj = new object();

Parallel.ForEach(
    Partitioner.Create(0, N),
    new ParallelOptions { MaxDegreeOfParallelism = threads },
    () => (sum: 0.0f, min: float.MaxValue, max: float.MinValue),  // Thread-local init
    (range, state, local) =>  // Loop body
    {
        for (int i = range.Item1; i < range.Item2; i++)
        {
            local.sum += data[i];
            if (data[i] < local.min) local.min = data[i];
            if (data[i] > local.max) local.max = data[i];
        }
        return local;
    },
    local =>  // Final reduction
    {
        lock (lockObj)
        {
            dpSum += local.sum;
            if (local.min < dpMin) dpMin = local.min;
            if (local.max > dpMax) dpMax = local.max;
        }
    }
);

double dpMs = sw.Elapsed.TotalMilliseconds;
bool dpCorrect = Math.Abs(dpSum - seqSum) < 0.01f && Math.Abs(dpMin - seqMin) < 0.01f && Math.Abs(dpMax - seqMax) < 0.01f;

Console.WriteLine($"[data-parallel] {dpMs:F2} ms, speedup={seqMs / dpMs:F2}x, " +
                  $"sum={dpSum:F2}, min={dpMin:F2}, max={dpMax:F2}, correct={dpCorrect}");

// Task-Parallel version with three separate tasks
sw.Restart();
float tpSum = 0, tpMin = float.MaxValue, tpMax = float.MinValue;

var sumTask = Task.Run(() =>
{
    float sum = 0;
    for (int i = 0; i < N; i++)
        sum += data[i];
    return sum;
});

var minTask = Task.Run(() =>
{
    float min = float.MaxValue;
    for (int i = 0; i < N; i++)
        if (data[i] < min) min = data[i];
    return min;
});

var maxTask = Task.Run(() =>
{
    float max = float.MinValue;
    for (int i = 0; i < N; i++)
        if (data[i] > max) max = data[i];
    return max;
});

tpSum = sumTask.Result;
tpMin = minTask.Result;
tpMax = maxTask.Result;

double tpMs = sw.Elapsed.TotalMilliseconds;
bool tpCorrect = Math.Abs(tpSum - seqSum) < 0.01f && Math.Abs(tpMin - seqMin) < 0.01f && Math.Abs(tpMax - seqMax) < 0.01f;

Console.WriteLine($"[task-parallel] {tpMs:F2} ms, speedup={seqMs / tpMs:F2}x, " +
                  $"sum={tpSum:F2}, min={tpMin:F2}, max={tpMax:F2}, correct={tpCorrect}");
