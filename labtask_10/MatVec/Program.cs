using System;
using System.Diagnostics;
using MPI;

class MatVec
{
    static bool useBarriers = true;
    static double distributeTime = 0;
    static double computeTime = 0;
    static double gatherTime = 0;

    static void BarrierAndStartTimer(Intracommunicator comm, Stopwatch sw)
    {
        if (useBarriers)
            comm.Barrier();
        sw.Restart();
    }

    static double BarrierAndStopTimer(Intracommunicator comm, Stopwatch sw)
    {
        if (useBarriers)
            comm.Barrier();
        return sw.Elapsed.TotalMilliseconds;
    }

    static void Main(string[] args)
    {
        using (new MPI.Environment(ref args))
        {
            Intracommunicator comm = Communicator.world;
            int rank = comm.Rank;
            int size = comm.Size;

            // Check for --no-barrier flag
            if (args.Length > 0 && args[0] == "--no-barrier")
                useBarriers = false;

            const int N = 2048;
            double[,] A = null;
            double[] x = null;
            double[] yReference = null;

            // Rank 0: Initialize matrix and vector
            if (rank == 0)
            {
                A = new double[N, N];
                x = new double[N];
                yReference = new double[N];

                Random rand = new Random(54321);
                for (int i = 0; i < N; i++)
                {
                    x[i] = rand.NextDouble();
                    for (int j = 0; j < N; j++)
                        A[i, j] = rand.NextDouble();
                }

                // Sequential reference
                for (int i = 0; i < N; i++)
                {
                    yReference[i] = 0;
                    for (int j = 0; j < N; j++)
                        yReference[i] += A[i, j] * x[j];
                }
            }

            // Calculate rows per rank with padding
            int baseRows = N / size;
            int remainder = N % size;
            int rowsPerRank = baseRows + (remainder > 0 ? 1 : 0);
            int paddedN = rowsPerRank * size;
            int padding = paddedN - N;

            // Pad matrix with zero rows
            if (rank == 0 && padding > 0)
            {
                double[,] paddedA = new double[paddedN, N];
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < N; j++)
                        paddedA[i, j] = A[i, j];
                for (int i = N; i < paddedN; i++)
                    for (int j = 0; j < N; j++)
                        paddedA[i, j] = 0;
                A = paddedA;
            }

            Stopwatch sw = Stopwatch.StartNew();

            // ===== PHASE 1: DISTRIBUTE =====
            BarrierAndStartTimer(comm, sw);

            // Broadcast vector x to all ranks
            if (rank == 0)
                comm.Broadcast(ref x, 0);
            else
            {
                x = new double[N];
                comm.Broadcast(ref x, 0);
            }

            // Scatter matrix rows
            double[,] localA = new double[rowsPerRank, N];
            if (rank == 0)
            {
                double[][,] chunks = new double[size][,];
                for (int r = 0; r < size; r++)
                {
                    chunks[r] = new double[rowsPerRank, N];
                    for (int i = 0; i < rowsPerRank; i++)
                        for (int j = 0; j < N; j++)
                            chunks[r][i, j] = A[r * rowsPerRank + i, j];
                }
                localA = comm.Scatter(chunks, 0);
            }
            else
            {
                localA = comm.Scatter<double[,]>(0);
            }

            distributeTime = BarrierAndStopTimer(comm, sw);

            // ===== PHASE 2: COMPUTE =====
            BarrierAndStartTimer(comm, sw);

            double[] localY = new double[rowsPerRank];
            for (int i = 0; i < rowsPerRank; i++)
            {
                localY[i] = 0;
                for (int j = 0; j < N; j++)
                    localY[i] += localA[i, j] * x[j];
            }

            computeTime = BarrierAndStopTimer(comm, sw);

            // ===== PHASE 3: GATHER =====
            BarrierAndStartTimer(comm, sw);

            double[] y = null;
            if (rank == 0)
            {
                double[][] allLocalY = comm.Gather(localY, 0);
                y = new double[paddedN];
                for (int r = 0; r < size; r++)
                    for (int i = 0; i < rowsPerRank; i++)
                        y[r * rowsPerRank + i] = allLocalY[r][i];
            }
            else
            {
                comm.Gather(localY, 0);
            }

            gatherTime = BarrierAndStopTimer(comm, sw);

            double totalTime = distributeTime + computeTime + gatherTime;

            // Rank 0: Verify and report
            if (rank == 0)
            {
                bool correct = true;
                double maxError = 0;
                for (int i = 0; i < N; i++)
                {
                    double error = Math.Abs(y[i] - yReference[i]);
                    if (error > maxError)
                        maxError = error;
                    if (error > 1e-10)
                        correct = false;
                }

                Console.WriteLine($"=== Distributed Matrix-Vector Multiplication (N={N}) ===");
                Console.WriteLine($"Ranks: {size}");
                Console.WriteLine($"Rows per rank: {rowsPerRank}");
                Console.WriteLine($"Padding rows: {padding}");
                Console.WriteLine($"Barriers: {(useBarriers ? "ON" : "OFF")}");
                Console.WriteLine($"Result correct: {(correct ? "YES" : "NO")}");
                Console.WriteLine($"Max error: {maxError:E}");
                Console.WriteLine($"Distribute time: {distributeTime:F2} ms");
                Console.WriteLine($"Compute time: {computeTime:F2} ms");
                Console.WriteLine($"Gather time: {gatherTime:F2} ms");
                Console.WriteLine($"Total time: {totalTime:F2} ms");
            }
        }
    }
}
