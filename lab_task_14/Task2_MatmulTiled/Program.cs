// MatmulTiled.cs - Lab 14, Task 2: shared-memory tiling vs the naive kernel (ILGPU)
using System;
using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;

const int Tile = 16, Reps = 5; // Tile must be a compile-time constant (shared memory size)
int[] sizes = { 256, 512, 1024, 2048 };

static void MatMulNaive(ArrayView<float> a, ArrayView<float> b, ArrayView<float> c, int n)
{
    int row = Grid.GlobalIndex.Y;
    int col = Grid.GlobalIndex.X;
    if (row >= n || col >= n) return;
    float sum = 0f;
    for (int k = 0; k < n; k++)
        sum += a[row * n + k] * b[k * n + col];
    c[row * n + col] = sum;
}

static void MatMulTiled(ArrayView<float> a, ArrayView<float> b, ArrayView<float> c, int n)
{
    var tileA = SharedMemory.Allocate<float>(Tile * Tile);
    var tileB = SharedMemory.Allocate<float>(Tile * Tile);
    
    int tx = Group.IdxX, ty = Group.IdxY;
    int row = Grid.IdxY * Tile + ty;
    int col = Grid.IdxX * Tile + tx;
    
    float sum = 0f;
    int tiles = (n + Tile - 1) / Tile;
    
    for (int t = 0; t < tiles; t++)
    {
        // TODO: load one tile of a and one tile of b into shared memory (0 outside the matrix)
        int aRow = row;
        int aCol = t * Tile + tx;
        int bRow = t * Tile + ty;
        int bCol = col;
        
        tileA[ty * Tile + tx] = (aRow < n && aCol < n) ? a[aRow * n + aCol] : 0f;
        tileB[ty * Tile + tx] = (bRow < n && bCol < n) ? b[bRow * n + bCol] : 0f;
        
        // TODO: wait until the whole tile is loaded
        Group.Barrier();
        
        // TODO: multiply the two tiles: sum over k of tileA[ty][k] * tileB[k][tx]
        for (int k = 0; k < Tile; k++)
            sum += tileA[ty * Tile + k] * tileB[k * Tile + tx];
        
        // TODO: wait again before the next iteration overwrites the tiles
        Group.Barrier();
    }
    
    if (row < n && col < n) c[row * n + col] = sum;
}

using var context = Context.CreateDefault();
using var acc = context.GetPreferredDevice(preferCPU: false).CreateAccelerator(context);

var naive = acc.LoadStreamKernel<ArrayView<float>, ArrayView<float>, ArrayView<float>, int>(
    MatMulNaive);
var tiled = acc.LoadStreamKernel<ArrayView<float>, ArrayView<float>, ArrayView<float>, int>(
    MatMulTiled);

Console.WriteLine($"device: {acc.Name} ({acc.AcceleratorType}), tile {Tile}x{Tile}");
Console.WriteLine("csv,N,naive_ms,tiled_ms,speedup,naive_GFLOPS,tiled_GFLOPS,correct");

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
    
    int blocks = (n + Tile - 1) / Tile;
    var config = new KernelConfig(new Index2D(blocks, blocks), new Index2D(Tile, Tile));
    
    double Time(Action<KernelConfig, ArrayView<float>, ArrayView<float>,
                       ArrayView<float>, int> k)
    {
        k(config, dA.View, dB.View, dC.View, n); // warm-up
        acc.Synchronize();
        var sw = Stopwatch.StartNew();
        for (int r = 0; r < Reps; r++) k(config, dA.View, dB.View, dC.View, n);
        acc.Synchronize();
        return sw.Elapsed.TotalMilliseconds / Reps;
    }
    
    double naiveMs = Time(naive);
    double tiledMs = Time(tiled);
    
    float[] hC = dC.GetAsArray1D(); // result of the tiled kernel
    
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
    
    double flop = 2.0 * n * n * (double)n;
    Console.WriteLine($"csv,{n},{naiveMs:F3},{tiledMs:F3},{naiveMs / tiledMs:F2}," +
                      $"{flop / (naiveMs * 1e6):F1},{flop / (tiledMs * 1e6):F1}," +
                      $"{(bad == 0 ? "YES" : "NO")}");
}
