using System.Runtime.InteropServices;
using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Input;

/// <summary>
/// Raw Input ile Precision Touchpad'in ham X/Y ve temas bilgisini okur.
/// Pencerenin WM_INPUT mesajları HandleRawInput'a iletilmelidir.
/// </summary>
public sealed class TouchpadReader : IDisposable
{
    readonly Dictionary<IntPtr, TouchpadInfo> _pads = new();

    /// <summary>Bulunan ilk geçerli touchpad.</summary>
    public TouchpadInfo? PrimaryPad { get; private set; }

    public event Action<TouchpadSample, TouchpadInfo>? SampleReceived;
    public event Action<TouchpadInfo>? PadDetected;

    public bool Register(IntPtr hwnd)
    {
        var rid = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = 0x0D,  // Digitizer
                usUsage = 0x05,      // Touch Pad
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = hwnd
            }
        };
        return RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    /// <summary>
    /// Bilgisayardaki touchpad'i parmak değmeden de bulur (boyutunu önceden öğrenmek için).
    /// </summary>
    public void DetectDevices()
    {
        uint count = 0;
        uint itemSize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
        if (GetRawInputDeviceList(null, ref count, itemSize) != 0 || count == 0) return;

        var list = new RAWINPUTDEVICELIST[count];
        if (GetRawInputDeviceList(list, ref count, itemSize) == uint.MaxValue) return;

        for (int i = 0; i < count; i++)
        {
            if (list[i].dwType != RIM_TYPEHID) continue;
            if (!IsTouchpad(list[i].hDevice)) continue;
            GetPad(list[i].hDevice);
        }
    }

    public void HandleRawInput(IntPtr hRawInput)
    {
        int hdrSize = Marshal.SizeOf<RAWINPUTHEADER>();
        uint size = 0;
        GetRawInputData(hRawInput, RID_INPUT, IntPtr.Zero, ref size, (uint)hdrSize);
        if (size == 0) return;

        IntPtr buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(hRawInput, RID_INPUT, buf, ref size, (uint)hdrSize) != size) return;

            var hdr = Marshal.PtrToStructure<RAWINPUTHEADER>(buf);
            if (hdr.dwType != RIM_TYPEHID) return;

            int sizeHid = Marshal.ReadInt32(buf, hdrSize);
            int count = Marshal.ReadInt32(buf, hdrSize + 4);

            var pad = GetPad(hdr.hDevice);
            if (!pad.Valid) return;

            for (int i = 0; i < count; i++)
            {
                byte[] report = new byte[sizeHid];
                Marshal.Copy(buf + hdrSize + 8 + i * sizeHid, report, 0, sizeHid);
                if (ParseReport(pad, report) is TouchpadSample sample)
                    SampleReceived?.Invoke(sample, pad);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    // ---------------------------------------------------------------

    static bool IsTouchpad(IntPtr hDevice)
    {
        // RID_DEVICE_INFO = 32 byte: cbSize(4) dwType(4) + birleşim; HID kısmında usUsagePage @20, usUsage @22
        uint size = 32;
        IntPtr buf = Marshal.AllocHGlobal((int)size);
        try
        {
            Marshal.WriteInt32(buf, 0, (int)size);
            if (GetRawInputDeviceInfo(hDevice, RIDI_DEVICEINFO, buf, ref size) == uint.MaxValue) return false;
            if ((uint)Marshal.ReadInt32(buf, 4) != RIM_TYPEHID) return false;
            ushort page = (ushort)Marshal.ReadInt16(buf, 20);
            ushort usage = (ushort)Marshal.ReadInt16(buf, 22);
            return page == 0x0D && usage == 0x05;
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    TouchpadInfo GetPad(IntPtr hDevice)
    {
        if (_pads.TryGetValue(hDevice, out var cached)) return cached;

        var pad = new TouchpadInfo();
        _pads[hDevice] = pad;

        uint size = 0;
        GetRawInputDeviceInfo(hDevice, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size);
        if (size == 0) return pad;

        IntPtr pre = Marshal.AllocHGlobal((int)size); // uygulama boyunca saklanır
        if (GetRawInputDeviceInfo(hDevice, RIDI_PREPARSEDDATA, pre, ref size) == uint.MaxValue)
        {
            Marshal.FreeHGlobal(pre);
            return pad;
        }
        pad.Preparsed = pre;

        if (HidP_GetCaps(pre, out var caps) != HIDP_STATUS_SUCCESS)
        {
            Marshal.FreeHGlobal(pre);
            pad.Preparsed = IntPtr.Zero;
            return pad;
        }

        ushort n = caps.NumberInputValueCaps;
        var vcaps = new HIDP_VALUE_CAPS[n];
        if (HidP_GetValueCaps(HIDP_INPUT, vcaps, ref n, pre) != HIDP_STATUS_SUCCESS)
        {
            Marshal.FreeHGlobal(pre);
            pad.Preparsed = IntPtr.Zero;
            return pad;
        }

        // İlk X (0x01/0x30) değerini bul, aynı link collection'daki Y'yi de al
        for (int i = 0; i < n; i++)
        {
            if (vcaps[i].UsagePage != 0x01 || vcaps[i].IsRange != 0 || vcaps[i].Usage != 0x30) continue;

            pad.LinkCollection = vcaps[i].LinkCollection;
            pad.XMin = vcaps[i].LogicalMin;
            pad.XMax = vcaps[i].LogicalMax;
            pad.WidthMm = PhysicalToMm(vcaps[i]);

            for (int j = 0; j < n; j++)
            {
                if (vcaps[j].UsagePage == 0x01 && vcaps[j].IsRange == 0 &&
                    vcaps[j].Usage == 0x31 && vcaps[j].LinkCollection == pad.LinkCollection)
                {
                    pad.YMin = vcaps[j].LogicalMin;
                    pad.YMax = vcaps[j].LogicalMax;
                    pad.HeightMm = PhysicalToMm(vcaps[j]);
                    pad.Valid = pad.XMax > pad.XMin && pad.YMax > pad.YMin;
                }
            }
            break;
        }

        // Boyutlardan biri okunamadıysa ikisini de bilinmiyor say
        if (pad.WidthMm <= 0 || pad.HeightMm <= 0)
            pad.WidthMm = pad.HeightMm = 0;

        if (pad.Valid)
        {
            PrimaryPad ??= pad;
            PadDetected?.Invoke(pad);
        }
        return pad;
    }

    /// <summary>
    /// HID fiziksel aralığını milimetreye çevirir. Okunamazsa veya mantıksızsa 0 döner.
    /// </summary>
    static double PhysicalToMm(HIDP_VALUE_CAPS c)
    {
        double range = c.PhysicalMax - c.PhysicalMin;
        if (range <= 0) return 0;

        int unitExp = (int)(c.UnitsExp & 0xF);
        if (unitExp > 7) unitExp -= 16;

        uint system = c.Units & 0xF;                 // 1 = SI doğrusal, 3 = İngiliz doğrusal
        int lengthExp = (int)((c.Units >> 4) & 0xF);
        if (lengthExp > 7) lengthExp -= 16;
        if (lengthExp != 1) return 0;                // uzunluk birimi değil

        double value = range * Math.Pow(10, unitExp);
        double mm = system switch
        {
            1 => value * 10.0,   // santimetre
            3 => value * 25.4,   // inç
            _ => 0
        };

        return mm is >= 20 and <= 400 ? mm : 0;     // makul bir touchpad boyutu değilse güvenme
    }

    static TouchpadSample? ParseReport(TouchpadInfo pad, byte[] report)
    {
        uint len = (uint)report.Length;

        if (HidP_GetUsageValue(HIDP_INPUT, 0x01, pad.LinkCollection, 0x30, out uint x, pad.Preparsed, report, len) != HIDP_STATUS_SUCCESS) return null;
        if (HidP_GetUsageValue(HIDP_INPUT, 0x01, pad.LinkCollection, 0x31, out uint y, pad.Preparsed, report, len) != HIDP_STATUS_SUCCESS) return null;

        // Tip Switch (0x0D / 0x42): parmak temas ediyor mu?
        var usages = new ushort[8];
        uint usageCount = (uint)usages.Length;
        bool touching = false;
        if (HidP_GetUsages(HIDP_INPUT, 0x0D, pad.LinkCollection, usages, ref usageCount, pad.Preparsed, report, len) == HIDP_STATUS_SUCCESS)
        {
            for (int i = 0; i < usageCount; i++)
                if (usages[i] == 0x42) touching = true;
        }

        // Contact ID (0x0D / 0x51): bu rapor hangi parmağa ait?
        int contactId = 0;
        if (HidP_GetUsageValue(HIDP_INPUT, 0x0D, pad.LinkCollection, 0x51, out uint cid, pad.Preparsed, report, len) == HIDP_STATUS_SUCCESS)
            contactId = (int)cid;

        double nx = (double)((int)x - pad.XMin) / (pad.XMax - pad.XMin);
        double ny = (double)((int)y - pad.YMin) / (pad.YMax - pad.YMin);
        return new TouchpadSample(touching, contactId, x, y, Math.Clamp(nx, 0, 1), Math.Clamp(ny, 0, 1));
    }

    public void Dispose()
    {
        foreach (var pad in _pads.Values)
        {
            if (pad.Preparsed != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(pad.Preparsed);
                pad.Preparsed = IntPtr.Zero;
            }
        }
        _pads.Clear();
        PrimaryPad = null;
    }
}
