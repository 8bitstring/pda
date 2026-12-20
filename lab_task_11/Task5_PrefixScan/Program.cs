// PrefixScan.cs - Lab 11, Task 5: Parallel Prefix Sum (Hillis-Steele and Blelloch)
using System;
using System.Diagnostics;
using System.Threading.Tasks;

int threads = args.Length > 0 ? int.Parse(args[0]) : Environment.ProcessorCount;
const int N = 1 << 22;  // 4,194,304 elements

var data = new int[N];
for (int i = 0; i < N; i++)
    data[i] = i % 10 + 1;  // Values 1-10

Console.WriteLine($"Prefix scan, N={N}, threads={threads}");

// Sequential scan
var sw = Stopwatch.StartNew();
var seqResult = new int[N];
seqResult[0] = data[0];
for (int i = 1; i < N; i++)
    seqResult[i] = seqResult[i - 1] + data[i];
double seqMs = sw.Elapsed.TotalMilliseconds;

Console.WriteLine($"[sequential] {seqMs:F2} ms, last={seqResult[N - 1]}");

// Hillis-Steele (work-inefficient but step-efficient)
sw.Restart();
var hsA = new int[N];
var hsB = new int[N];
Array.Copy(data, hsA, N);

for (int d = 1; d < N; d *= 2)
{
    Parallel.For(0, N, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
    {
        if (i >= d)
            hsB[i] = hsA[i] + hsA[i - d];
        else
            hsB[i] = hsA[i];
    });
    
    // Swap buffers
    var temp = hsA;
    hsA = hsB;
    hsB = temp;
}

double hsMs = sw.Elapsed.TotalMilliseconds;
bool hsCorrect = hsA[N - 1] == seqResult[N - 1];
for (int i = 0; i < Math.Min(100, N); i++)
{
    if (hsA[i] != seqResult[i])
    {
        hsCorrect = false;
        break;
    }
}

Console.WriteLine($"[Hillis-Steele] {hsMs:F2} ms, last={hsA[N - 1]}, correct={hsCorrect}");

// Blelloch (work-efficient)
sw.Restart();
var blelloch = new int[N];
Array.Copy(data, blelloch, N);

// Up-sweep (reduce) phase
for (int d = 1; d < N; d *= 2)
{
    Parallel.For(0, N / (2 * d), new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
    {
        int idx = (i + 1) * 2 * d - 1;
        if (idx < N)
            blelloch[idx] += blelloch[idx - d];
    });
}

blelloch[N - 1] = 0;  // Set root to identity

// Down-sweep phase
for (int d = N / 2; d >= 1; d /= 2)
{
    Parallel.For(0, N / (2 * d), new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
    {
        int idx = (i + 1) * 2 * d - 1;
        if (idx < N)
        {
            int temp = blelloch[idx - d];
            blelloch[idx - d] = blelloch[idx];
            blelloch[idx] += temp;
        }
    });
}

// Convert exclusive to inclusive scan
for (int i = N - 1; i > 0; i--)
    blelloch[i] = blelloch[i - 1] + data[i];
blelloch[0] = data[0];

double blMs = sw.Elapsed.TotalMilliseconds;
bool blCorrect = blelloch[N - 1] == seqResult[N - 1];
for (int i = 0; i < Math.Min(100, N); i++)
{
    if (blelloch[i] != seqResult[i])
    {
        blCorrect = false;
        break;
    }
}

Console.WriteLine($"[Blelloch] {blMs:F2} ms, last={blelloch[N - 1]}, correct={blCorrect}");
