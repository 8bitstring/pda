// HotspotDemo.cs - Lab 15: a small program with a clear bottleneck, for profiling and tuning
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;

int n = args.Length > 0 ? int.Parse(args[0]) : 1024;
string mode = args.Length > 1 ? args[1] : "both"; // "base", "opt" or "both"

[MethodImpl(MethodImplOptions.NoInlining)]
static void InitMatrix(float[] m, int n, long seed)
{
    for (long i = 0; i < (long)n * n; i++)
        m[i] = (float)((i * seed) % 101) / 101f;
}

// Baseline: i-j-k loop order. The inner loop walks down a column of b (stride n).
[MethodImpl(MethodImplOptions.NoInlining)]
static void MatMulBaseline(float[] a, float[] b, float[] c, int n)
{
    for (int i = 0; i < n; i++)
        for (int j = 0; j < n; j++)
        {
            float sum = 0f;
            for (int k = 0; k < n; k++)
                sum += a[i * n + k] * b[k * n + j];
            c[i * n + j] = sum;
        }
}

// Optimised version: i-k-j order - inner loop reads b and writes c along a row
[MethodImpl(MethodImplOptions.NoInlining)]
static void MatMulOptimized(float[] a, float[] b, float[] c, int n)
{
    // Clear output matrix first
    Array.Clear(c, 0, c.Length);
    
    // i-k-j loop order: inner loop walks along rows (stride 1) instead of columns
    for (int i = 0; i < n; i++)
        for (int k = 0; k < n; k++)
        {
            float aik = a[i * n + k];
            for (int j = 0; j < n; j++)
                c[i * n + j] += aik * b[k * n + j];
        }
}

[MethodImpl(MethodImplOptions.NoInlining)]
static double Checksum(float[] c)
{
    double s = 0.0;
    foreach (float v in c) s += v;
    return s;
}

var A = new float[n * n]; var B = new float[n * n];
var C1 = new float[n * n]; var C2 = new float[n * n];

InitMatrix(A, n, 37);
InitMatrix(B, n, 53);

double baseMs = 0, optMs = 0;
var sw = new Stopwatch();

if (mode != "opt")
{
    sw.Restart();
    MatMulBaseline(A, B, C1, n);
    baseMs = sw.Elapsed.TotalMilliseconds;
}

if (mode != "base")
{
    sw.Restart();
    MatMulOptimized(A, B, C2, n);
    optMs = sw.Elapsed.TotalMilliseconds;
}

if (mode != "both")
{
    double ms = mode == "base" ? baseMs : optMs;
    Console.WriteLine($"[hotspot] n={n} mode={mode} time={ms:F1} ms " +
                      $"checksum={Checksum(mode == "base" ? C1 : C2):F3}");
    return;
}

double maxDiff = 0.0;
for (int i = 0; i < n * n; i++) maxDiff = Math.Max(maxDiff, Math.Abs((double)C1[i] - C2[i]));

Console.WriteLine($"[hotspot] n={n} checksum={Checksum(C1):F3}");
Console.WriteLine("csv,N,baseline_ms,optimized_ms,speedup,max_abs_diff,correct");
Console.WriteLine($"csv,{n},{baseMs:F1},{optMs:F1},{baseMs / optMs:F2},{maxDiff:E2}," +
                  $"{(maxDiff < 1e-2 ? "YES" : "NO")}");
