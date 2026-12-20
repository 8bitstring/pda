// MatmulNaive.cs - Lab 14, Task 1: naive global-memory matrix multiplication (ILGPU)
using System;
using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;

const int Block = 16, Reps = 5;
int[] sizes = { 256, 512, 1024, 2048 };

static void MatMulNaive(ArrayView<float> a, ArrayView<float> b, ArrayView<float> c, int n)
{
    // TODO: compute row and col of this thread's output element (global index in y and x)
    int row = Grid.GlobalIndex.Y;
    int col = Grid.GlobalIndex.X;
    
    // TODO: skip threads outside the matrix, then sum a[row][k] * b[k][col] over k
    if (row >= n || col >= n) return;
    
    float sum = 0f;
    for (int k = 0; k < n; k++)
        sum += a[row * n + k] * b[k * n + col];
    c[row * n + col] = sum;
}

using var context = Context.CreateDefault();
using var acc = context.GetPreferredDevice(preferCPU: false).CreateAccelerator(context);
var kernel = acc.LoadStreamKernel<ArrayView<float>, ArrayView<float>, ArrayView<float>, int>(
    MatMulNaive);

Console.WriteLine($"device: {acc.Name} ({acc.AcceleratorType}), block {Block}x{Block}");
Console.WriteLine("csv,N,kernel_ms,GFLOPS,correct");

foreach (int n in sizes)
{
    var hA = new float[n * n]; var hB = new float[n * n];
    for (long i = 0; i < (long)n * n; i++)
    {
        hA[i] = (float)((i * 37) % 101) / 101f;
        hB[i] = (float)((i * 53) % 103) / 103f;
    }
    
    using var dA = acc.Allocate1D(hA);
    using var dB = acc.Allocate1D(hB);
    using var dC = acc.Allocate1D<float>(n * n);
    
    int blocks = (n + Block - 1) / Block;
    var config = new KernelConfig(new Index2D(blocks, blocks), new Index2D(Block, Block));
    
    kernel(config, dA.View, dB.View, dC.View, n); // warm-up (compiles the kernel)
    acc.Synchronize();
    
    // TODO: time Reps launches with a Stopwatch (synchronize before stopping), divide by Reps
    var sw = Stopwatch.StartNew();
    for (int r = 0; r < Reps; r++)
    {
        kernel(config, dA.View, dB.View, dC.View, n);
    }
    acc.Synchronize();
    sw.Stop();
    double ms = sw.Elapsed.TotalMilliseconds / Reps;
    
    float[] hC = dC.GetAsArray1D();
    
    long bad = 0;
    int step = n >= 16 ? n / 16 : 1;
    for (int row = 0; row < n; row += step)
        for (int col = 0; col < n; col++)
        {
            double reference = 0.0;
            for (int k = 0; k < n; k++) reference += (double)hA[row * n + k] * hB[k * n + col];
            double diff = Math.Abs(reference - hC[row * n + col]);
            if (diff > 1e-3 * (1.0 + Math.Abs(reference))) bad++;
        }
    
    double gflops = 2.0 * n * n * (double)n / (ms * 1e6);
    Console.WriteLine($"csv,{n},{ms:F3},{gflops:F1},{(bad == 0 ? "YES" : "NO")}");
}
