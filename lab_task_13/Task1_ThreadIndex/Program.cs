// ThreadIndex.cs - Lab 13, Task 1: list every thread's global index (ILGPU)
using System;
using ILGPU;
using ILGPU.Runtime;

const int Blocks = 3, Threads = 4, Total = Blocks * Threads;

using var context = Context.CreateDefault();
Device device = context.GetPreferredDevice(preferCPU: false);
using var accelerator = device.CreateAccelerator(context);

Console.WriteLine($"device: {accelerator.Name} ({accelerator.AcceleratorType})");
Console.WriteLine($"warp size: {accelerator.WarpSize}");

// Each thread writes its own indices; the host prints them afterwards.
static void WhoAmI(ArrayView<int> blockOut, ArrayView<int> threadOut, ArrayView<int> globalOut)
{
    // TODO: compute the global index from the group (block) and thread indices
    int gid = Grid.GlobalIndex.X;
    blockOut[gid] = Grid.IdxX;
    threadOut[gid] = Group.IdxX;
    globalOut[gid] = gid;
}

var kernel = accelerator.LoadStreamKernel<ArrayView<int>, ArrayView<int>, ArrayView<int>>(WhoAmI);

using var bBuf = accelerator.Allocate1D<int>(Total);
using var tBuf = accelerator.Allocate1D<int>(Total);
using var gBuf = accelerator.Allocate1D<int>(Total);

// TODO: launch with Blocks groups of Threads threads, then synchronize
kernel(new KernelConfig(Blocks, Threads), bBuf.View, tBuf.View, gBuf.View);
accelerator.Synchronize();

int[] b = bBuf.GetAsArray1D(), t = tBuf.GetAsArray1D(), g = gBuf.GetAsArray1D();

for (int i = 0; i < Total; i++)
{
    int warp = t[i] / accelerator.WarpSize;
    Console.WriteLine($"block {b[i]} thread {t[i]} -> global {g[i],2} (warp {warp})");
}
