using System;
using System.Diagnostics;
using MPI;

class ArraySum
{
    static void Main(string[] args)
    {
        using (new MPI.Environment(ref args))
        {
            Intracommunicator comm = Communicator.world;
            int rank = comm.Rank;
            int size = comm.Size;

            const int N = 10_000_000;
            int[] data = null;
            long referenceSum = 0;
            int referenceMax = 0;

            // Rank 0: Initialize data and compute reference
            if (rank == 0)
            {
                data = new int[N];
                Random rand = new Random(12345);
                for (int i = 0; i < N; i++)
                    data[i] = rand.Next(1, 1000);

                // Sequential reference
                referenceSum = 0;
                referenceMax = data[0];
                foreach (int val in data)
                {
                    referenceSum += val;
                    if (val > referenceMax)
                        referenceMax = val;
                }
            }

            // Calculate chunk size with padding
            int baseChunk = N / size;
            int remainder = N % size;
            int chunkSize = baseChunk + (remainder > 0 ? 1 : 0);
            int paddedN = chunkSize * size;
            int padding = paddedN - N;

            // Prepare padded data on rank 0
            if (rank == 0)
            {
                if (padding > 0)
                {
                    Array.Resize(ref data, paddedN);
                    for (int i = N; i < paddedN; i++)
                        data[i] = 0; // Pad with zeros
                }
            }

            comm.Barrier();
            Stopwatch sw = Stopwatch.StartNew();

            // Scatter: Distribute chunks to all ranks
            int[] localChunk = new int[chunkSize];
            if (rank == 0)
            {
                int[][] chunks = new int[size][];
                for (int r = 0; r < size; r++)
                {
                    chunks[r] = new int[chunkSize];
                    Array.Copy(data, r * chunkSize, chunks[r], 0, chunkSize);
                }
                localChunk = comm.Scatter(chunks, 0);
            }
            else
            {
                localChunk = comm.Scatter<int[]>(0);
            }

            // Local computation: sum and max
            long localSum = 0;
            int localMax = localChunk[0];
            foreach (int val in localChunk)
            {
                localSum += val;
                if (val > localMax)
                    localMax = val;
            }

            // Reduce: Combine results
            long globalSum = comm.Reduce(localSum, Operation<long>.Add, 0);
            int globalMax = comm.Reduce(localMax, Operation<int>.Max, 0);

            sw.Stop();
            comm.Barrier();

            // Rank 0: Verify and report
            if (rank == 0)
            {
                bool sumCorrect = (globalSum == referenceSum);
                bool maxCorrect = (globalMax == referenceMax);

                Console.WriteLine($"=== Distributed Array Sum (N={N}) ===");
                Console.WriteLine($"Ranks: {size}");
                Console.WriteLine($"Chunk size: {chunkSize}");
                Console.WriteLine($"Padding: {padding}");
                Console.WriteLine($"Reference sum: {referenceSum}");
                Console.WriteLine($"Distributed sum: {globalSum}");
                Console.WriteLine($"Sum correct: {(sumCorrect ? "YES" : "NO")}");
                Console.WriteLine($"Reference max: {referenceMax}");
                Console.WriteLine($"Distributed max: {globalMax}");
                Console.WriteLine($"Max correct: {(maxCorrect ? "YES" : "NO")}");
                Console.WriteLine($"Time: {sw.Elapsed.TotalMilliseconds:F2} ms");
            }
        }
    }
}
