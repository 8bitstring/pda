// Mandelbrot.cs - Lab 11, Tasks 2-4: Static and Dynamic Load Balancing
using System;
using System.Diagnostics;
using System.Threading;

int workers = args.Length > 0 ? int.Parse(args[0]) : Environment.ProcessorCount;
const int Width = 1024, Height = 1024, MaxIter = 1000;
const int Chunk = 4;  // Work unit size for dynamic version

var image = new int[Height * Width];
var workerTimes = new double[workers];
var workerUnits = new int[workers];

Console.WriteLine($"Mandelbrot {Width}x{Height}, max_iter={MaxIter}, workers={workers}, chunk={Chunk}");

// Sequential version for checksum
var sw = Stopwatch.StartNew();
int seqChecksum = 0;
for (int row = 0; row < Height; row++)
{
    for (int col = 0; col < Width; col++)
    {
        double x0 = (col / (double)Width) * 3.5 - 2.5;
        double y0 = (row / (double)Height) * 2.0 - 1.0;
        double x = 0, y = 0;
        int iter = 0;
        while (x * x + y * y <= 4.0 && iter < MaxIter)
        {
            double xtemp = x * x - y * y + x0;
            y = 2 * x * y + y0;
            x = xtemp;
            iter++;
        }
        image[row * Width + col] = iter;
        seqChecksum += iter;
    }
}
double seqMs = sw.Elapsed.TotalMilliseconds;
Console.WriteLine($"[sequential] {seqMs:F2} ms, checksum={seqChecksum}");

// Static block decomposition
Array.Clear(image);
Array.Clear(workerTimes);
Array.Clear(workerUnits);

var threads = new Thread[workers];
var barrier = new Barrier(workers + 1);

for (int id = 0; id < workers; id++)
{
    int workerId = id;
    threads[id] = new Thread(() => StaticWorker(workerId, workers, barrier));
    threads[id].Start();
}

sw.Restart();
barrier.SignalAndWait();  // Start
barrier.SignalAndWait();  // End
double staticMs = sw.Elapsed.TotalMilliseconds;

for (int i = 0; i < workers; i++)
    threads[i].Join();

int staticChecksum = 0;
for (int i = 0; i < image.Length; i++)
    staticChecksum += image[i];

double minTime = workerTimes.Min();
double maxTime = workerTimes.Max();
double imbalance = maxTime / minTime;
double efficiency = (minTime * workers) / (maxTime * workers) * 100.0;

Console.WriteLine($"[static] {staticMs:F2} ms, imbalance={imbalance:F2}, efficiency={efficiency:F1}%, checksum={staticChecksum}, correct={(staticChecksum == seqChecksum ? "YES" : "NO")}");

for (int i = 0; i < workers; i++)
    Console.WriteLine($"  worker{i}: {workerUnits[i]} rows, {workerTimes[i]:F2} ms");

// Dynamic work queue
Array.Clear(image);
Array.Clear(workerTimes);
Array.Clear(workerUnits);

int nextRow = 0;
threads = new Thread[workers];
barrier = new Barrier(workers + 1);

for (int id = 0; id < workers; id++)
{
    int workerId = id;
    threads[id] = new Thread(() => DynamicWorker(workerId, barrier, ref nextRow));
    threads[id].Start();
}

sw.Restart();
barrier.SignalAndWait();  // Start
barrier.SignalAndWait();  // End
double dynamicMs = sw.Elapsed.TotalMilliseconds;

for (int i = 0; i < workers; i++)
    threads[i].Join();

int dynamicChecksum = 0;
for (int i = 0; i < image.Length; i++)
    dynamicChecksum += image[i];

minTime = workerTimes.Min();
maxTime = workerTimes.Max();
double dynImbalance = maxTime / minTime;
double dynEfficiency = (minTime * workers) / (maxTime * workers) * 100.0;

Console.WriteLine($"[dynamic] {dynamicMs:F2} ms, imbalance={dynImbalance:F2}, efficiency={dynEfficiency:F1}%, checksum={dynamicChecksum}, correct={(dynamicChecksum == seqChecksum ? "YES" : "NO")}");

for (int i = 0; i < workers; i++)
    Console.WriteLine($"  worker{i}: {workerUnits[i]} units, {workerTimes[i]:F2} ms");

void StaticWorker(int id, int numWorkers, Barrier barrier)
{
    // Static block decomposition: each worker gets a contiguous block of rows
    int rowsPerWorker = Height / numWorkers;
    int startRow = id * rowsPerWorker;
    int endRow = (id == numWorkers - 1) ? Height : (id + 1) * rowsPerWorker;
    
    workerUnits[id] = endRow - startRow;
    
    barrier.SignalAndWait();  // Sync start
    var sw = Stopwatch.StartNew();
    
    for (int row = startRow; row < endRow; row++)
    {
        for (int col = 0; col < Width; col++)
        {
            double x0 = (col / (double)Width) * 3.5 - 2.5;
            double y0 = (row / (double)Height) * 2.0 - 1.0;
            double x = 0, y = 0;
            int iter = 0;
            while (x * x + y * y <= 4.0 && iter < MaxIter)
            {
                double xtemp = x * x - y * y + x0;
                y = 2 * x * y + y0;
                x = xtemp;
                iter++;
            }
            image[row * Width + col] = iter;
        }
    }
    
    workerTimes[id] = sw.Elapsed.TotalMilliseconds;
    barrier.SignalAndWait();  // Sync end
}

void DynamicWorker(int id, Barrier barrier, ref int nextRow)
{
    int unitsProcessed = 0;
    
    barrier.SignalAndWait();  // Sync start
    var sw = Stopwatch.StartNew();
    
    while (true)
    {
        // Atomically claim next work unit (chunk of rows)
        int startRow = Interlocked.Add(ref nextRow, Chunk) - Chunk;
        if (startRow >= Height) break;
        
        int endRow = Math.Min(startRow + Chunk, Height);
        unitsProcessed++;
        
        for (int row = startRow; row < endRow; row++)
        {
            for (int col = 0; col < Width; col++)
            {
                double x0 = (col / (double)Width) * 3.5 - 2.5;
                double y0 = (row / (double)Height) * 2.0 - 1.0;
                double x = 0, y = 0;
                int iter = 0;
                while (x * x + y * y <= 4.0 && iter < MaxIter)
                {
                    double xtemp = x * x - y * y + x0;
                    y = 2 * x * y + y0;
                    x = xtemp;
                    iter++;
                }
                image[row * Width + col] = iter;
            }
        }
    }
    
    workerTimes[id] = sw.Elapsed.TotalMilliseconds;
    workerUnits[id] = unitsProcessed;
    barrier.SignalAndWait();  // Sync end
}
