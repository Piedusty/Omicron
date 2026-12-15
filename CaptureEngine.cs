using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace Omicron;

public sealed record Quality(string Name, int MaxH, int Fps, int Bitrate);

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumeratorCom { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
    void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    void RegisterEndpointNotificationCallback(IntPtr client);
    void UnregisterEndpointNotificationCallback(IntPtr client);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    void Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    void OpenPropertyStore(int access, out IntPtr props);
    void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    void GetState(out int state);
}

[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient
{
    void Initialize(int shareMode, uint flags, long duration, long period, IntPtr format, IntPtr sessionGuid);
    void GetBufferSize(out uint frames);
    void GetStreamLatency(out long latency);
    void GetCurrentPadding(out uint padding);
    void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
    void GetMixFormat(out IntPtr format);
    void GetDevicePeriod(out long defaultPeriod, out long minPeriod);
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle(IntPtr handle);
    void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
}

[ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioCaptureClient
{
    void GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePos, out ulong qpcPos);
    void ReleaseBuffer(uint frames);
    void GetNextPacketSize(out uint frames);
}

[StructLayout(LayoutKind.Sequential)]
struct Box { public uint L, T, F, R, B, K; }

[StructLayout(LayoutKind.Sequential)]
struct Mapped { public IntPtr Data; public uint RowPitch, DepthPitch; }

[StructLayout(LayoutKind.Sequential)]
struct TexDesc { public uint W, H, Mip, Arr, Fmt, SampleCount, SampleQuality, Usage, Bind, Cpu, Misc; }

static unsafe class N
{
    public static readonly Guid IID_DxgiDevice = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
    public static readonly Guid IID_Multithread = new("9B7E4E00-342C-4106-A19F-4F2704F689F0");
    public static readonly Guid IID_Access = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
    public static readonly Guid IID_Tex2D = new("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
    public static readonly Guid IID_Interop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    public static readonly Guid IID_Item = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");

    public static readonly Guid MT_MAJOR = new("48EBA18E-F8C9-4687-BF11-0A74C9F96A8F");
    public static readonly Guid MT_SUB = new("F7E34C9A-42E8-4714-B74B-CB29D72C35E5");
    public static readonly Guid MT_BITRATE = new("20332624-FB0D-4D9E-BD0D-CBF6786C102E");
    public static readonly Guid MT_INTERLACE = new("E2724BB8-E676-4806-B4B2-A8D6EFB44CCD");
    public static readonly Guid MT_SIZE = new("1652C33D-D6B2-4012-B834-72030849A37D");
    public static readonly Guid MT_RATE = new("C459A2E8-3D2C-4E44-B132-FEE5156C7BB0");
    public static readonly Guid MT_PAR = new("C6376A1E-8D0A-4027-BE45-6D9A0AD39BB6");
    public static readonly Guid MT_STRIDE = new("644B4E48-1E02-4516-B0EB-C01CA9D49AC6");
    public static readonly Guid MT_PROFILE = new("AD76A80B-2D5C-4E0B-B375-64E520137036");
    public static readonly Guid MT_CH = new("37E48BF5-645E-4C5B-89DE-ADA9E29B696A");
    public static readonly Guid MT_SR = new("5FAEEAE7-0290-4C31-9E8A-C534F68D9DBA");
    public static readonly Guid MT_BITS = new("F2DEB57F-40FA-4764-AA33-ED4F2D1FF669");
    public static readonly Guid MT_BLOCK = new("322DE230-9EEB-43BD-AB7A-FF412251541D");
    public static readonly Guid MT_BPS = new("1AAB75C8-CFEF-451C-AB95-AC034B8E1731");
    public static readonly Guid MT_AAC_PAYLOAD = new("BFBABE79-7434-4D1C-94F0-72A3B9E17188");
    public static readonly Guid MT_AAC_LEVEL = new("7632F0E6-9538-4D61-ACDA-EA29C8C14456");
    public static readonly Guid Video = new("73646976-0000-0010-8000-00AA00389B71");
    public static readonly Guid Audio = new("73647561-0000-0010-8000-00AA00389B71");
    public static readonly Guid H264 = new("34363248-0000-0010-8000-00AA00389B71");
    public static readonly Guid RGB32 = new("00000016-0000-0010-8000-00AA00389B71");
    public static readonly Guid AAC = new("00001610-0000-0010-8000-00AA00389B71");
    public static readonly Guid PCM = new("00000001-0000-0010-8000-00AA00389B71");
    public static readonly Guid HW = new("A634A91C-822B-41B9-A494-4DE4643612B0");
    public static readonly Guid NoThrottle = new("08B845D8-2B74-4AFE-9D53-BE16D2D5AE4F");
    public static readonly Guid Container = new("150FF23F-4ABC-478B-AC4F-E1916FBA1CA5");
    public static readonly Guid Mp4 = new("DC6CD05D-B9D0-40EF-BD35-FA622C1AB28A");

    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, uint driverType, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr ctx);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr graphicsDevice);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr cls, ref Guid iid, out IntPtr factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int len, out IntPtr h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point pt, uint flags);
    [DllImport("mfplat.dll")] static extern int MFStartup(uint version, uint flags);
    [DllImport("mfplat.dll")] public static extern int MFCreateMediaType(out IntPtr type);
    [DllImport("mfplat.dll")] public static extern int MFCreateAttributes(out IntPtr attrs, uint size);
    [DllImport("mfplat.dll")] public static extern int MFCreateMemoryBuffer(uint bytes, out IntPtr buffer);
    [DllImport("mfplat.dll")] public static extern int MFCreateSample(out IntPtr sample);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] public static extern int MFCreateSinkWriterFromURL(string url, IntPtr stream, IntPtr attrs, out IntPtr writer);
    [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);

    static bool inited;
    static readonly object initLock = new();
    public static IntPtr DevPtr, Ctx;
    public static IDirect3DDevice Device = null!;

    public static void* VTable(IntPtr p, int slot) => (*(void***)p)[slot];
    public static void Chk(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    public static void Rel(ref IntPtr p) { if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; } }

    public static void TrimMemory()
    {
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
    }

    public static int QI(IntPtr p, Guid iid, out IntPtr result)
    {
        IntPtr o = IntPtr.Zero;
        int hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)VTable(p, 0))(p, &iid, &o);
        result = o;
        return hr;
    }

    public static void Init()
    {
        lock (initLock)
        {
            if (inited) return;
            Chk(MFStartup(0x00020070, 0));
            Chk(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out DevPtr, out _, out Ctx));
            Chk(QI(DevPtr, IID_DxgiDevice, out IntPtr dxgi));
            Chk(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out IntPtr gd));
            Device = MarshalInterface<IDirect3DDevice>.FromAbi(gd);
            Marshal.Release(gd);
            Marshal.Release(dxgi);
            if (QI(DevPtr, IID_Multithread, out IntPtr mt) >= 0)
            {
                ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)VTable(mt, 5))(mt, 1);
                Marshal.Release(mt);
            }
            inited = true;
        }
    }

    public static IntPtr MonitorOf(Rectangle bounds) =>
        MonitorFromPoint(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), 2);

    public static GraphicsCaptureItem ItemForMonitor(IntPtr hmon)
    {
        const string cls = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Chk(WindowsCreateString(cls, cls.Length, out IntPtr hs));
        Guid iidInterop = IID_Interop;
        int hr = RoGetActivationFactory(hs, ref iidInterop, out IntPtr factory);
        WindowsDeleteString(hs);
        Chk(hr);
        Guid iidItem = IID_Item;
        IntPtr o = IntPtr.Zero;
        hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)VTable(factory, 4))(factory, hmon, &iidItem, &o);
        Marshal.Release(factory);
        Chk(hr);
        var item = MarshalInspectable<GraphicsCaptureItem>.FromAbi(o);
        Marshal.Release(o);
        return item;
    }

    public static IntPtr NewType() { Chk(MFCreateMediaType(out IntPtr t)); return t; }
    public static void U32(IntPtr a, Guid k, uint v) => Chk(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, int>)VTable(a, 21))(a, &k, v));
    public static void U64(IntPtr a, Guid k, ulong v) => Chk(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, ulong, int>)VTable(a, 22))(a, &k, v));
    public static void Gd(IntPtr a, Guid k, Guid v) => Chk(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, Guid*, int>)VTable(a, 24))(a, &k, &v));
    public static void Sz(IntPtr a, Guid k, int x, int y) => U64(a, k, ((ulong)(uint)x << 32) | (uint)y);

    public static int AddStream(IntPtr w, IntPtr type, out uint index)
    {
        uint i = 0;
        int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, int>)VTable(w, 3))(w, type, &i);
        index = i;
        return hr;
    }
    public static int SetInput(IntPtr w, uint stream, IntPtr type) => ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)VTable(w, 4))(w, stream, type, IntPtr.Zero);
    public static int Begin(IntPtr w) => ((delegate* unmanaged[Stdcall]<IntPtr, int>)VTable(w, 5))(w);
    public static int Write(IntPtr w, uint stream, IntPtr sample) => ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int>)VTable(w, 6))(w, stream, sample);
    public static int Fin(IntPtr w) => ((delegate* unmanaged[Stdcall]<IntPtr, int>)VTable(w, 11))(w);

    public static byte* Lock(IntPtr b)
    {
        byte* p = null; uint max = 0, cur = 0;
        Chk(((delegate* unmanaged[Stdcall]<IntPtr, byte**, uint*, uint*, int>)VTable(b, 3))(b, &p, &max, &cur));
        return p;
    }

    public static void Unlock(IntPtr b, uint length)
    {
        ((delegate* unmanaged[Stdcall]<IntPtr, int>)VTable(b, 4))(b);
        Chk(((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)VTable(b, 6))(b, length));
    }

    public static IntPtr MakeSample(IntPtr buffer, long time, long duration)
    {
        Chk(MFCreateSample(out IntPtr s));
        Chk(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)VTable(s, 42))(s, buffer));
        Chk(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)VTable(s, 36))(s, time));
        Chk(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)VTable(s, 38))(s, duration));
        return s;
    }
}

sealed unsafe class AudioSrc : IDisposable
{
    readonly IAudioClient client;
    readonly IAudioCaptureClient cap;
    readonly int ch, sr, bits;
    readonly bool isFloat;
    readonly List<float> buf = new();
    float[] tmp = new float[8192];
    double pos;
    float pl, pr;

    public AudioSrc(bool loopback)
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        en.GetDefaultAudioEndpoint(loopback ? 0 : 1, 0, out var dev);
        var iid = new Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
        dev.Activate(ref iid, 23, IntPtr.Zero, out var o);
        client = (IAudioClient)o;
        client.GetMixFormat(out var pf);
        byte* f = (byte*)pf;
        ushort tag = *(ushort*)f;
        ch = *(ushort*)(f + 2);
        sr = *(int*)(f + 4);
        bits = *(ushort*)(f + 14);
        isFloat = tag == 3 || (tag == 0xFFFE && *(uint*)(f + 24) == 3);
        client.Initialize(0, loopback ? 0x00020000u : 0u, 10_000_000, 0, pf, IntPtr.Zero);
        Marshal.FreeCoTaskMem(pf);
        var iidc = new Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
        client.GetService(ref iidc, out var c);
        cap = (IAudioCaptureClient)c;
        client.Start();
    }

    float Rd(byte* p)
    {
        if (isFloat) return *(float*)p;
        if (bits == 16) return *(short*)p / 32768f;
        if (bits == 32) return *(int*)p / 2147483648f;
        if (bits == 24) return (p[0] << 8 | p[1] << 16 | p[2] << 24) / 2147483648f;
        return 0f;
    }

    public void Drain()
    {
        try
        {
            while (true)
            {
                cap.GetNextPacketSize(out uint n);
                if (n == 0) break;
                cap.GetBuffer(out IntPtr d, out uint fr, out uint fl, out _, out _);
                Convert((byte*)d, (int)fr, (fl & 2) != 0);
                cap.ReleaseBuffer(fr);
            }
        }
        catch { }
    }

    void Convert(byte* d, int fr, bool silent)
    {
        if (fr <= 0) return;
        if (tmp.Length < fr * 2) tmp = new float[fr * 2];
        if (silent) Array.Clear(tmp, 0, fr * 2);
        else
        {
            int bp = bits / 8;
            for (int i = 0; i < fr; i++)
            {
                float l = Rd(d + i * ch * bp);
                float r = ch > 1 ? Rd(d + (i * ch + 1) * bp) : l;
                tmp[2 * i] = l;
                tmp[2 * i + 1] = r;
            }
        }
        if (sr == 48000)
        {
            for (int i = 0; i < fr * 2; i++) buf.Add(tmp[i]);
            return;
        }
        double step = sr / 48000.0;
        while (pos < fr)
        {
            int i = (int)pos;
            float t = (float)(pos - i);
            float l0, r0;
            if (i == 0) { l0 = pl; r0 = pr; } else { l0 = tmp[2 * (i - 1)]; r0 = tmp[2 * (i - 1) + 1]; }
            float l1 = tmp[2 * i], r1 = tmp[2 * i + 1];
            buf.Add(l0 + (l1 - l0) * t);
            buf.Add(r0 + (r1 - r0) * t);
            pos += step;
        }
        pos -= fr;
        pl = tmp[2 * fr - 2];
        pr = tmp[2 * fr - 1];
    }

    public void Take(float[] mix, int frames, float gain)
    {
        int n = Math.Min(frames, buf.Count / 2);
        for (int i = 0; i < n * 2; i++) mix[i] += buf[i] * gain;
        if (n > 0) buf.RemoveRange(0, n * 2);
        if (buf.Count > 24000) buf.RemoveRange(0, buf.Count - 9600);
    }

    public void Clear() => buf.Clear();

    public void Dispose()
    {
        try { client.Stop(); } catch { }
        try { Marshal.ReleaseComObject(cap); } catch { }
        try { Marshal.ReleaseComObject(client); } catch { }
    }
}

public sealed unsafe class Recorder
{
    public string FilePath = "";
    public string Warning = "";
    public string? Fault;
    public bool IsPaused => paused;
    public TimeSpan Elapsed => TimeSpan.FromTicks(Ticks());

    Direct3D11CaptureFramePool? pool;
    GraphicsCaptureSession? session;
    Rectangle? crop;
    int outW, outH, fps, lastW, lastH, latestBytes, stW, stH;
    long dur;
    IntPtr wr, latest, staging;
    uint vIdx, aIdx;
    volatile bool hasAudio, running, paused, closed;
    bool shut;
    long t0, pauseStart, pausedAcc;
    readonly object frameLock = new(), writeLock = new(), gpuLock = new(), stateLock = new();
    Thread? vThread, aThread;
    ManualResetEventSlim? audioReady, audioGo;

    static long Now() => (long)(Stopwatch.GetTimestamp() * (10_000_000.0 / Stopwatch.Frequency));

    long Ticks()
    {
        lock (stateLock)
        {
            if (t0 == 0) return 0;
            long end = paused ? pauseStart : Now();
            return Math.Max(0, end - t0 - pausedAcc);
        }
    }

    public void Pause()
    {
        lock (stateLock) { if (paused || !running) return; pauseStart = Now(); paused = true; }
    }

    public void Resume()
    {
        lock (stateLock) { if (!paused) return; pausedAcc += Now() - pauseStart; paused = false; }
    }

    public void Start(GraphicsCaptureItem item, Rectangle? cropRect, Quality q, string path, bool cursor, bool sys, bool mic)
    {
        N.Init();
        N.timeBeginPeriod(1);
        FilePath = path;
        crop = cropRect;
        fps = q.Fps;
        dur = 10_000_000L / fps;
        var sz = item.Size;
        int sw0 = cropRect?.Width ?? sz.Width, sh0 = cropRect?.Height ?? sz.Height;
        double sc = 1;
        if (q.MaxH > 0 && sh0 > q.MaxH) sc = (double)q.MaxH / sh0;
        if (sw0 * sc > 4096) sc = 4096.0 / sw0;
        outW = Math.Max(128, ((int)(sw0 * sc)) & ~1);
        outH = Math.Max(96, ((int)(sh0 * sc)) & ~1);
        try
        {
            if (sys || mic)
            {
                audioReady = new ManualResetEventSlim();
                audioGo = new ManualResetEventSlim();
                aThread = new Thread(() => AudioLoop(sys, mic)) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
                aThread.Start();
                audioReady.Wait();
            }
            try { OpenWriter(path, q.Bitrate, true); }
            catch
            {
                N.Rel(ref wr);
                try { File.Delete(path); } catch { }
                OpenWriter(path, q.Bitrate, false);
            }
            latestBytes = outW * outH * 4;
            latest = Marshal.AllocHGlobal(latestBytes);
            new Span<byte>((void*)latest, latestBytes).Clear();
            lastW = sz.Width;
            lastH = sz.Height;
            pool = Direct3D11CaptureFramePool.CreateFreeThreaded(N.Device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 3, sz);
            pool.FrameArrived += (p, _) => OnFrame(p);
            session = pool.CreateCaptureSession(item);
            try { session.IsCursorCaptureEnabled = cursor; } catch { }
            running = true;
            lock (stateLock) { t0 = Now(); }
            audioGo?.Set();
            vThread = new Thread(VideoLoop) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            vThread.Start();
            session.StartCapture();
        }
        catch
        {
            Shutdown(false);
            throw;
        }
    }

    void OpenWriter(string path, int bitrate, bool hw)
    {
        N.Chk(N.MFCreateAttributes(out IntPtr at, 4));
        N.U32(at, N.HW, hw ? 1u : 0u);
        N.U32(at, N.NoThrottle, 1);
        N.Gd(at, N.Container, N.Mp4);
        int hr = N.MFCreateSinkWriterFromURL(path, IntPtr.Zero, at, out wr);
        N.Rel(ref at);
        N.Chk(hr);

        IntPtr mo = N.NewType();
        N.Gd(mo, N.MT_MAJOR, N.Video);
        N.Gd(mo, N.MT_SUB, N.H264);
        N.U32(mo, N.MT_BITRATE, (uint)bitrate);
        N.U32(mo, N.MT_INTERLACE, 2);
        N.Sz(mo, N.MT_SIZE, outW, outH);
        N.Sz(mo, N.MT_RATE, fps, 1);
        N.Sz(mo, N.MT_PAR, 1, 1);
        N.U32(mo, N.MT_PROFILE, 100);
        N.Chk(N.AddStream(wr, mo, out vIdx));
        N.Rel(ref mo);

        IntPtr mi = N.NewType();
        N.Gd(mi, N.MT_MAJOR, N.Video);
        N.Gd(mi, N.MT_SUB, N.RGB32);
        N.U32(mi, N.MT_INTERLACE, 2);
        N.Sz(mi, N.MT_SIZE, outW, outH);
        N.Sz(mi, N.MT_RATE, fps, 1);
        N.Sz(mi, N.MT_PAR, 1, 1);
        N.U32(mi, N.MT_STRIDE, (uint)(outW * 4));
        N.Chk(N.SetInput(wr, vIdx, mi));
        N.Rel(ref mi);

        if (hasAudio)
        {
            IntPtr ao = N.NewType();
            N.Gd(ao, N.MT_MAJOR, N.Audio);
            N.Gd(ao, N.MT_SUB, N.AAC);
            N.U32(ao, N.MT_BITS, 16);
            N.U32(ao, N.MT_SR, 48000);
            N.U32(ao, N.MT_CH, 2);
            N.U32(ao, N.MT_BPS, 16000);
            N.U32(ao, N.MT_BLOCK, 1);
            N.U32(ao, N.MT_AAC_PAYLOAD, 0);
            N.U32(ao, N.MT_AAC_LEVEL, 0x29);
            N.Chk(N.AddStream(wr, ao, out aIdx));
            N.Rel(ref ao);

            IntPtr ai = N.NewType();
            N.Gd(ai, N.MT_MAJOR, N.Audio);
            N.Gd(ai, N.MT_SUB, N.PCM);
            N.U32(ai, N.MT_BITS, 16);
            N.U32(ai, N.MT_SR, 48000);
            N.U32(ai, N.MT_CH, 2);
            N.U32(ai, N.MT_BLOCK, 4);
            N.U32(ai, N.MT_BPS, 192000);
            N.Chk(N.SetInput(wr, aIdx, ai));
            N.Rel(ref ai);
        }
        N.Chk(N.Begin(wr));
    }

    public void Stop() => Shutdown(true);

    void Shutdown(bool finalize)
    {
        if (shut) return;
        shut = true;
        running = false;
        closed = true;
        audioGo?.Set();
        try { session?.Dispose(); } catch { }
        try { pool?.Dispose(); } catch { }
        vThread?.Join(3000);
        aThread?.Join(3000);
        lock (gpuLock) { }
        if (wr != IntPtr.Zero)
        {
            if (finalize)
            {
                try { N.Chk(N.Fin(wr)); } catch (Exception ex) { Fault ??= ex.Message; }
            }
            N.Rel(ref wr);
        }
        N.Rel(ref staging);
        if (latest != IntPtr.Zero) { Marshal.FreeHGlobal(latest); latest = IntPtr.Zero; }
        N.timeEndPeriod(1);
    }

    void OnFrame(Direct3D11CaptureFramePool p)
    {
        if (closed || !running || !Monitor.TryEnter(gpuLock))
        {
            try { p.TryGetNextFrame()?.Dispose(); } catch { }
            return;
        }
        try
        {
            using var f = p.TryGetNextFrame();
            if (f == null) return;
            var cs = f.ContentSize;
            if (!paused && !closed) Grab(f, cs.Width, cs.Height);
            if (cs.Width != lastW || cs.Height != lastH)
            {
                lastW = cs.Width;
                lastH = cs.Height;
                p.Recreate(N.Device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 3, cs);
            }
        }
        catch { }
        finally { Monitor.Exit(gpuLock); }
    }

    void EnsureStaging(int w, int h)
    {
        if (staging != IntPtr.Zero && stW == w && stH == h) return;
        N.Rel(ref staging);
        var d = new TexDesc { W = (uint)w, H = (uint)h, Mip = 1, Arr = 1, Fmt = 87, SampleCount = 1, SampleQuality = 0, Usage = 3, Bind = 0, Cpu = 0x20000, Misc = 0 };
        IntPtr t = IntPtr.Zero;
        N.Chk(((delegate* unmanaged[Stdcall]<IntPtr, TexDesc*, IntPtr, IntPtr*, int>)N.VTable(N.DevPtr, 5))(N.DevPtr, &d, IntPtr.Zero, &t));
        staging = t;
        stW = w;
        stH = h;
    }

    void Grab(Direct3D11CaptureFrame f, int cw, int ch)
    {
        int x0 = 0, y0 = 0, x1 = cw, y1 = ch;
        if (crop is Rectangle c)
        {
            x0 = Math.Max(0, c.X);
            y0 = Math.Max(0, c.Y);
            x1 = Math.Min(cw, c.Right);
            y1 = Math.Min(ch, c.Bottom);
        }
        int w = x1 - x0, h = y1 - y0;
        if (w < 2 || h < 2) return;
        IntPtr sp = MarshalInterface<IDirect3DSurface>.FromManaged(f.Surface);
        IntPtr acc = IntPtr.Zero, tex = IntPtr.Zero;
        try
        {
            if (N.QI(sp, N.IID_Access, out acc) < 0) return;
            Guid iidT = N.IID_Tex2D;
            if (((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)N.VTable(acc, 3))(acc, &iidT, &tex) < 0) return;
            EnsureStaging(w, h);
            var bx = new Box { L = (uint)x0, T = (uint)y0, F = 0, R = (uint)x1, B = (uint)y1, K = 1 };
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, Box*, void>)N.VTable(N.Ctx, 46))(N.Ctx, staging, 0, 0, 0, 0, tex, 0, &bx);
            Mapped m = default;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, Mapped*, int>)N.VTable(N.Ctx, 14))(N.Ctx, staging, 0, 1, 0, &m) < 0) return;
            try
            {
                lock (frameLock) { Scale((byte*)m.Data, (int)m.RowPitch, w, h, (byte*)latest, outW, outH); }
            }
            finally
            {
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)N.VTable(N.Ctx, 15))(N.Ctx, staging, 0);
            }
        }
        finally
        {
            N.Rel(ref tex);
            N.Rel(ref acc);
            Marshal.Release(sp);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Lerp(uint a, uint b, uint t)
    {
        uint rb = (((a & 0x00FF00FFu) * (256 - t) + (b & 0x00FF00FFu) * t) >> 8) & 0x00FF00FFu;
        uint ag = (((a >> 8) & 0x00FF00FFu) * (256 - t) + ((b >> 8) & 0x00FF00FFu) * t) & 0xFF00FF00u;
        return rb | ag;
    }

    static void Scale(byte* s, int pitch, int sw, int sh, byte* d, int dw, int dh)
    {
        if (sw == dw && sh == dh)
        {
            for (int y = 0; y < dh; y++) Buffer.MemoryCopy(s + (long)y * pitch, d + (long)y * dw * 4, dw * 4, dw * 4);
            return;
        }
        long xr = ((long)sw << 16) / dw, yr = ((long)sh << 16) / dh;
        for (int y = 0; y < dh; y++)
        {
            long sy = (((long)y * 2 + 1) * yr >> 1) - 0x8000;
            if (sy < 0) sy = 0;
            int y0 = (int)(sy >> 16), y1 = Math.Min(y0 + 1, sh - 1);
            if (y0 > sh - 1) y0 = sh - 1;
            uint fy = (uint)((sy & 0xFFFF) >> 8);
            uint* r0 = (uint*)(s + (long)y0 * pitch);
            uint* r1 = (uint*)(s + (long)y1 * pitch);
            uint* o = (uint*)(d + (long)y * dw * 4);
            for (int x = 0; x < dw; x++)
            {
                long sx = (((long)x * 2 + 1) * xr >> 1) - 0x8000;
                if (sx < 0) sx = 0;
                int x0 = (int)(sx >> 16), x1 = Math.Min(x0 + 1, sw - 1);
                if (x0 > sw - 1) x0 = sw - 1;
                uint fx = (uint)((sx & 0xFFFF) >> 8);
                o[x] = Lerp(Lerp(r0[x0], r0[x1], fx), Lerp(r1[x0], r1[x1], fx), fy);
            }
        }
    }

    void VideoLoop()
    {
        long last = -1;
        while (running)
        {
            if (paused) { Thread.Sleep(5); continue; }
            long now = Ticks();
            long idx = now / dur;
            if (idx <= last)
            {
                long wait = (last + 1) * dur - now;
                Thread.Sleep(wait >= 15000 ? 1 : 0);
                continue;
            }
            try { WriteVideo(idx * dur); last = idx; }
            catch (Exception ex) { Fault = ex.Message; return; }
        }
    }

    void WriteVideo(long ts)
    {
        IntPtr buf = IntPtr.Zero, smp = IntPtr.Zero;
        try
        {
            N.Chk(N.MFCreateMemoryBuffer((uint)latestBytes, out buf));
            byte* p = N.Lock(buf);
            lock (frameLock) { Buffer.MemoryCopy((void*)latest, p, latestBytes, latestBytes); }
            N.Unlock(buf, (uint)latestBytes);
            smp = N.MakeSample(buf, ts, dur);
            lock (writeLock) { N.Chk(N.Write(wr, vIdx, smp)); }
        }
        finally
        {
            N.Rel(ref smp);
            N.Rel(ref buf);
        }
    }

    void AudioLoop(bool sys, bool mic)
    {
        var srcs = new List<AudioSrc>();
        try
        {
            if (sys)
            {
                try { srcs.Add(new AudioSrc(true)); } catch { Warning += "System audio unavailable. "; }
            }
            if (mic)
            {
                try { srcs.Add(new AudioSrc(false)); } catch { Warning += "Microphone unavailable. "; }
            }
            hasAudio = srcs.Count > 0;
        }
        finally { audioReady!.Set(); }
        if (!hasAudio) return;
        audioGo!.Wait();
        long written = 0;
        var mix = new float[9600];
        float gain = srcs.Count > 1 ? 0.75f : 1f;
        try
        {
            while (running)
            {
                Thread.Sleep(10);
                foreach (var s in srcs) s.Drain();
                if (paused)
                {
                    foreach (var s in srcs) s.Clear();
                    continue;
                }
                long target = Ticks() * 48000 / 10_000_000;
                while (target - written >= 480 && running)
                {
                    int n = (int)Math.Min(target - written, 4800);
                    Array.Clear(mix, 0, n * 2);
                    foreach (var s in srcs) s.Take(mix, n, gain);
                    WriteAudio(mix, n, written);
                    written += n;
                }
            }
        }
        catch (Exception ex) { Fault ??= ex.Message; }
        finally { foreach (var s in srcs) s.Dispose(); }
    }

    void WriteAudio(float[] mix, int n, long written)
    {
        int bytes = n * 4;
        IntPtr buf = IntPtr.Zero, smp = IntPtr.Zero;
        try
        {
            N.Chk(N.MFCreateMemoryBuffer((uint)bytes, out buf));
            short* p = (short*)N.Lock(buf);
            for (int i = 0; i < n * 2; i++)
            {
                float v = mix[i];
                if (v > 1f) v = 1f; else if (v < -1f) v = -1f;
                p[i] = (short)(v * 32767f);
            }
            N.Unlock(buf, (uint)bytes);
            smp = N.MakeSample(buf, written * 10_000_000L / 48000, n * 10_000_000L / 48000);
            lock (writeLock) { N.Chk(N.Write(wr, aIdx, smp)); }
        }
        finally
        {
            N.Rel(ref smp);
            N.Rel(ref buf);
        }
    }
}
