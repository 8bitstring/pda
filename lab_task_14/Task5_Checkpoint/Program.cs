// Checkpoint.cs - Lab 14, optional Task 5: checkpoint and restart of a long loop
using System;
using System.IO;
using System.Threading;

const uint Magic = 0x43504b54;
const string FinalFile = "state.ckpt", TempFile = "state.tmp";

long total = args.Length > 0 ? long.Parse(args[0]) : 200_000_000L;
long every = args.Length > 1 ? long.Parse(args[1]) : 20_000_000L;
int sleepMs = args.Length > 2 ? int.Parse(args[2]) : 0;

static uint Checksum(long iter, double acc)
{
    uint h = 2166136261;
    foreach (byte b in BitConverter.GetBytes(iter)) h = (h ^ b) * 16777619;
    foreach (byte b in BitConverter.GetBytes(acc)) h = (h ^ b) * 16777619;
    return h;
}

static bool Load(out long iter, out double acc)
{
    iter = 0; acc = 0.0;
    if (!File.Exists(FinalFile)) return false;
    try
    {
        using var br = new BinaryReader(File.OpenRead(FinalFile));
        uint magic = br.ReadUInt32();
        long it = br.ReadInt64();
        double ac = br.ReadDouble();
        uint check = br.ReadUInt32();
        if (magic != Magic || check != Checksum(it, ac)) return false;
        iter = it; acc = ac;
        return true;
    }
    catch (Exception) { return false; }
}

static void Save(long iter, double acc)
{
    // TODO: write the state to TempFile, flush it to disk, then move it over FinalFile
    using (var bw = new BinaryWriter(File.Create(TempFile)))
    {
        bw.Write(Magic);
        bw.Write(iter);
        bw.Write(acc);
        bw.Write(Checksum(iter, acc));
        bw.Flush();
    }
    
    // Flush to disk and move atomically
    using (var fs = File.OpenRead(TempFile))
    {
        fs.Flush(true);
    }
    
    File.Move(TempFile, FinalFile, true);
}

long start = 0; double sum = 0.0;

// TODO: if a valid checkpoint exists, load it and report the iteration the run resumes from
if (Load(out long resumeIter, out double resumeAcc))
{
    start = resumeIter;
    sum = resumeAcc;
    Console.WriteLine($"resuming from iteration {start}");
}
else
{
    Console.WriteLine($"starting from iteration 0");
}

long done = start;
for (long i = start; i < total; i++)
{
    sum += Math.Sin(i * 1.0e-6) / (1.0 + (i % 7));
    done = i + 1;
    if (done % every == 0 && done < total)
    {
        Save(done, sum);
        Console.WriteLine($"checkpoint at iteration {done}");
        if (sleepMs > 0) Thread.Sleep(sleepMs);
    }
}

Console.WriteLine($"done: iterations={done} result={sum:F12}");
File.Delete(FinalFile);
