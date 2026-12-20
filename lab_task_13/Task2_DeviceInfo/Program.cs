// DeviceInfo.cs - Lab 13, Task 2: report the accelerator's memory and execution limits
using System;
using ILGPU;
using ILGPU.Runtime;

using var context = Context.CreateDefault();

Console.WriteLine("Available devices:");
foreach (var d in context) 
    Console.WriteLine($"  {d.Name} ({d.AcceleratorType})");

Device device = context.GetPreferredDevice(preferCPU: false);

// TODO: create the accelerator for the chosen device
using var acc = device.CreateAccelerator(context);

Console.WriteLine($"\nDevice: {acc.Name} ({acc.AcceleratorType})");

Console.WriteLine("\n[Memory hierarchy]");
// TODO: print global, shared (per group) and constant memory sizes
Console.WriteLine($"global memory           : {acc.MemorySize / (1024.0 * 1024.0 * 1024.0):F2} GiB");
Console.WriteLine($"shared memory per group : {acc.MaxSharedMemoryPerGroup / 1024.0:F2} KiB");
Console.WriteLine($"constant memory         : {acc.MaxConstantMemory / 1024.0:F2} KiB");

Console.WriteLine("\n[Execution resources]");
Console.WriteLine($"multiprocessors         : {acc.NumMultiprocessors}");
Console.WriteLine($"warp size               : {acc.WarpSize}");
Console.WriteLine($"max threads per group   : {acc.MaxNumThreadsPerGroup}");
Console.WriteLine($"max group size (x,y,z)  : {acc.MaxGroupSize}");
Console.WriteLine($"max grid size (x,y,z)   : {acc.MaxGridSize}");

Console.WriteLine("\nregisters and L2 size are not exposed by ILGPU");
Console.WriteLine("(use nvidia-smi -q or the C edition for those)");
