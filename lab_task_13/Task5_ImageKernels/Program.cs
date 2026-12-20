// ImageKernels.cs - Lab 13, optional Task 5: grayscale and 3x3 box blur (ILGPU)
using System;
using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;

const int W = 2048, H = 2048;

static void Gray(Index2D idx, ArrayView<byte> rgb, ArrayView<byte> gray, int w)
{
    int x = idx.X, y = idx.Y;
    // TODO: gray = (77 r + 150 g + 29 b) >> 8 for pixel (x, y)
    if (x >= w || y >= w) return; // guard for 2D launch
    
    int pixelIdx = y * w + x;
    int rgbIdx = 3 * pixelIdx;
    
    byte r = rgb[rgbIdx];
    byte g = rgb[rgbIdx + 1];
    byte b = rgb[rgbIdx + 2];
    
    gray[pixelIdx] = (byte)((77 * r + 150 * g + 29 * b) >> 8);
}

static void Blur(Index2D idx, ArrayView<byte> src, ArrayView<byte> dst, int w, int h)
{
    int x = idx.X, y = idx.Y;
    // TODO: average the 3x3 neighbourhood, clamping coordinates at the borders
    if (x >= w || y >= h) return;
    
    int sum = 0;
    for (int dy = -1; dy <= 1; dy++)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            // Manual clamp to avoid Math.Clamp (not supported in ILGPU)
            int yy = y + dy;
            if (yy < 0) yy = 0;
            if (yy >= h) yy = h - 1;
            
            int xx = x + dx;
            if (xx < 0) xx = 0;
            if (xx >= w) xx = w - 1;
            
            sum += src[yy * w + xx];
        }
    }
    dst[y * w + x] = (byte)(sum / 9);
}

var rgbHost = new byte[W * H * 3];
for (int y = 0; y < H; y++)
    for (int x = 0; x < W; x++)
    {
        int p = 3 * (y * W + x);
        rgbHost[p] = (byte)(x * 255 / W);
        rgbHost[p + 1] = (byte)(y * 255 / H);
        rgbHost[p + 2] = (byte)((((x / 64) + (y / 64)) % 2) == 1 ? 220 : 30);
    }

var refGray = new byte[W * H]; 
var refBlur = new byte[W * H];

for (int i = 0; i < W * H; i++)
    refGray[i] = (byte)((77 * rgbHost[3 * i] + 150 * rgbHost[3 * i + 1]
                        + 29 * rgbHost[3 * i + 2]) >> 8);

for (int y = 0; y < H; y++)
    for (int x = 0; x < W; x++)
    {
        int sum = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int yy = Math.Clamp(y + dy, 0, H - 1);
                int xx = Math.Clamp(x + dx, 0, W - 1);
                sum += refGray[yy * W + xx];
            }
        refBlur[y * W + x] = (byte)(sum / 9);
    }

using var context = Context.CreateDefault();
using var acc = context.GetPreferredDevice(preferCPU: false).CreateAccelerator(context);

var grayK = acc.LoadAutoGroupedStreamKernel<
    Index2D, ArrayView<byte>, ArrayView<byte>, int>(Gray);
var blurK = acc.LoadAutoGroupedStreamKernel<
    Index2D, ArrayView<byte>, ArrayView<byte>, int, int>(Blur);

using var dRgb = acc.Allocate1D(rgbHost);
using var dGray = acc.Allocate1D<byte>(W * H);
using var dBlur = acc.Allocate1D<byte>(W * H);

var sw = Stopwatch.StartNew();
grayK(new Index2D(W, H), dRgb.View, dGray.View, W);
acc.Synchronize();
double grayMs = sw.Elapsed.TotalMilliseconds;

sw.Restart();
blurK(new Index2D(W, H), dGray.View, dBlur.View, W, H);
acc.Synchronize();
double blurMs = sw.Elapsed.TotalMilliseconds;

byte[] g = dGray.GetAsArray1D(), b = dBlur.GetAsArray1D();

long badG = 0, badB = 0;
for (int i = 0; i < W * H; i++)
{
    if (g[i] != refGray[i]) badG++;
    if (b[i] != refBlur[i]) badB++;
}

Console.WriteLine($"[image] {W}x{H} on {acc.Name}");
string okG = badG == 0 ? "YES" : "NO", okB = badB == 0 ? "YES" : "NO";
Console.WriteLine($"  grayscale: {grayMs:F3} ms correct={okG} (mismatches={badG})");
Console.WriteLine($"  box blur : {blurMs:F3} ms correct={okB} (mismatches={badB})");
