using System.Diagnostics;
using System.Globalization;

const int Cols = 1000;
const int StepsPerCell = 500;
const int BaseRows = 400;
const long DefaultSerialSteps = 12_000_000;
const int Repetitions = 5;
const int VerifiedCells = 2_000;

int workers = args.Length > 0
    ? int.Parse(args[0], CultureInfo.InvariantCulture)
    : Environment.ProcessorCount;
int scale = args.Length > 1
    ? int.Parse(args[1], CultureInfo.InvariantCulture)
    : 1;
long serialSteps = args.Length > 2
    ? long.Parse(args[2], CultureInfo.InvariantCulture)
    : DefaultSerialSteps;

if (workers < 1) workers = 1;
if (scale < 1) scale = 1;
if (serialSteps < 1) serialSteps = -serialSteps;

int rows = BaseRows * scale;
uint[] results = new uint[(long)rows * Cols];

double bestTotal = double.PositiveInfinity;
double bestSerial = 0.0;
double bestParallel = 0.0;
ulong bestChecksum = 0;
bool bestCorrect = false;

RunOnce(results, rows, workers, serialSteps, out _, out _, out _, out _, out _);

for (int rep = 1; rep <= Repetitions; rep++)
{
    RunOnce(results, rows, workers, serialSteps,
        out double serialMs, out double parallelMs, out ulong checksum,
        out bool correct, out uint serialState);

    double totalMs = serialMs + parallelMs;

    Console.WriteLine(
        $"RESULT p={workers} scale={scale} rows={rows} serial_steps={serialSteps} " +
        $"rep={rep} total_ms={totalMs.ToString("F3", CultureInfo.InvariantCulture)} " +
        $"serial_ms={serialMs.ToString("F3", CultureInfo.InvariantCulture)} " +
        $"parallel_ms={parallelMs.ToString("F3", CultureInfo.InvariantCulture)} " +
        $"checksum={checksum} correct={(correct ? "YES" : "NO")} " +
        $"serial_state={serialState}");

    if (totalMs < bestTotal)
    {
        bestTotal = totalMs;
        bestSerial = serialMs;
        bestParallel = parallelMs;
        bestChecksum = checksum;
        bestCorrect = correct;
    }
}

Console.WriteLine(
    $"BEST p={workers} scale={scale} rows={rows} serial_steps={serialSteps} " +
    $"total_ms={bestTotal.ToString("F3", CultureInfo.InvariantCulture)} " +
    $"serial_ms={bestSerial.ToString("F3", CultureInfo.InvariantCulture)} " +
    $"parallel_ms={bestParallel.ToString("F3", CultureInfo.InvariantCulture)} " +
    $"checksum={bestChecksum} correct={(bestCorrect ? "YES" : "NO")}");

static void RunOnce(uint[] results, int rows, int workers, long serialSteps,
    out double serialMs, out double parallelMs, out ulong checksum,
    out bool correct, out uint serialState)
{
    Stopwatch sw = new();

    serialState = 2463534242u;
    sw.Start();
    uint state = serialState;
    for (long i = 0; i < serialSteps; i++)
    {
        state = state * 1664525u + 1013904223u;
    }
    sw.Stop();
    serialState = state;
    serialMs = sw.Elapsed.TotalMilliseconds;

    sw.Restart();
    Parallel.For(0, rows,
        new ParallelOptions { MaxDegreeOfParallelism = workers },
        row =>
        {
            int offset = row * Cols;
            for (int col = 0; col < Cols; col++)
            {
                uint x = CellSeed(row, col);
                for (int k = 0; k < StepsPerCell; k++)
                {
                    x = x * 1664525u + 1013904223u;
                }
                results[offset + col] = x;
            }
        });
    sw.Stop();
    parallelMs = sw.Elapsed.TotalMilliseconds;

    checksum = 1469598103934665603UL;
    for (long i = 0; i < results.LongLength; i++)
    {
        checksum ^= results[i];
        checksum *= 1099511628211UL;
    }
    checksum ^= serialState;

    correct = VerifySample(results, rows);
}

static bool VerifySample(uint[] results, int rows)
{
    uint sampleState = 88172645u;
    for (int n = 0; n < VerifiedCells; n++)
    {
        sampleState = sampleState * 1664525u + 1013904223u;
        long index = sampleState % (uint)results.Length;
        int row = (int)(index / Cols);
        int col = (int)(index % Cols);

        uint x = CellSeed(row, col);
        for (int k = 0; k < StepsPerCell; k++)
        {
            x = x * 1664525u + 1013904223u;
        }

        if (results[index] != x)
        {
            return false;
        }
    }
    return true;
}

static uint CellSeed(int row, int col)
    => (uint)(row * 73856093) ^ (uint)(col * 19349663) ^ 0x9E3779B9u;
