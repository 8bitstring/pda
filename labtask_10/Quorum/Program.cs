using System;
using System.Collections.Generic;
using System.Linq;
using MPI;

class Quorum
{
    class Replica
    {
        public int Version;
        public string Value;
    }

    static void Main(string[] args)
    {
        using (new MPI.Environment(ref args))
        {
            Intracommunicator comm = Communicator.world;
            int rank = comm.Rank;
            int size = comm.Size;

            if (size < 3)
            {
                if (rank == 0)
                    Console.WriteLine("This program requires at least 3 ranks (1 client + N replicas)");
                return;
            }

            int N = size - 1; // Number of replica ranks
            int W = 3;
            int R = 3;

            // Parse W and R from command line
            if (args.Length >= 2)
            {
                W = int.Parse(args[0]);
                R = int.Parse(args[1]);
            }

            const int Trials = 300;

            if (rank == 0)
            {
                // CLIENT RANK
                Console.WriteLine($"=== Quorum-Based Replicated Key-Value Store ===");
                Console.WriteLine($"N (replicas): {N}");
                Console.WriteLine($"W (write quorum): {W}");
                Console.WriteLine($"R (read quorum): {R}");
                Console.WriteLine($"W + R = {W + R}, W + R > N? {(W + R > N ? "YES" : "NO")}");
                Console.WriteLine($"Trials: {Trials}");
                Console.WriteLine();

                int freshReads = 0;
                int staleReads = 0;

                Random rand = new Random(99999);

                for (int trial = 0; trial < Trials; trial++)
                {
                    // WRITE PHASE
                    int writeVersion = trial + 1;
                    string writeValue = $"value_{writeVersion}";

                    // Select W random replicas for write
                    List<int> writeReplicas = new List<int>();
                    List<int> available = Enumerable.Range(1, N).ToList();
                    for (int i = 0; i < W; i++)
                    {
                        int idx = rand.Next(available.Count);
                        writeReplicas.Add(available[idx]);
                        available.RemoveAt(idx);
                    }

                    // Send write request to W replicas
                    foreach (int replicaRank in writeReplicas)
                    {
                        int[] writeMsg = { 1, writeVersion }; // 1 = WRITE
                        comm.Send(writeMsg, replicaRank, 0);
                        comm.Send(writeValue, replicaRank, 1);
                    }

                    // Wait for W acknowledgements
                    for (int i = 0; i < W; i++)
                    {
                        int ack = comm.Receive<int>(Communicator.anySource, 2);
                    }

                    // READ PHASE
                    // Select R random replicas for read
                    List<int> readReplicas = new List<int>();
                    available = Enumerable.Range(1, N).ToList();
                    for (int i = 0; i < R; i++)
                    {
                        int idx = rand.Next(available.Count);
                        readReplicas.Add(available[idx]);
                        available.RemoveAt(idx);
                    }

                    // Send read request to R replicas
                    foreach (int replicaRank in readReplicas)
                    {
                        int[] readMsg = { 2, 0 }; // 2 = READ
                        comm.Send(readMsg, replicaRank, 0);
                    }

                    // Collect R responses and find highest version
                    int maxVersion = 0;
                    string latestValue = "";
                    for (int i = 0; i < R; i++)
                    {
                        int[] response = new int[2];
                        comm.Receive(Communicator.anySource, 3, ref response);
                        int version = response[0];
                        string value = comm.Receive<string>(Communicator.anySource, 4);

                        if (version > maxVersion)
                        {
                            maxVersion = version;
                            latestValue = value;
                        }
                    }

                    // Check if read is fresh
                    if (maxVersion == writeVersion && latestValue == writeValue)
                        freshReads++;
                    else
                        staleReads++;
                }

                // Send termination signal to all replicas
                for (int replicaRank = 1; replicaRank <= N; replicaRank++)
                {
                    int[] terminateMsg = { 0, 0 }; // 0 = TERMINATE
                    comm.Send(terminateMsg, replicaRank, 0);
                }

                Console.WriteLine($"=== Results ===");
                Console.WriteLine($"Fresh reads: {freshReads}");
                Console.WriteLine($"Stale reads: {staleReads}");
                Console.WriteLine($"Guarantee holds: {((W + R > N && staleReads == 0) || (W + R <= N) ? "YES" : "NO")}");
            }
            else
            {
                // REPLICA RANK
                Replica replica = new Replica { Version = 0, Value = "" };

                while (true)
                {
                    int[] request = new int[2];
                    comm.Receive(0, 0, ref request);
                    int operation = request[0];
                    int version = request[1];

                    if (operation == 0) // TERMINATE
                        break;
                    else if (operation == 1) // WRITE
                    {
                        string value = comm.Receive<string>(0, 1);
                        replica.Version = version;
                        replica.Value = value;

                        // Send acknowledgement
                        comm.Send(1, 0, 2);
                    }
                    else if (operation == 2) // READ
                    {
                        // Send current version and value
                        int[] response = { replica.Version, 0 };
                        comm.Send(response, 0, 3);
                        comm.Send(replica.Value, 0, 4);
                    }
                }
            }
        }
    }
}
