using System;

namespace HylandBoost.Core
{
    // No Unity types here, so tests/GpuVendorCheck can run it with cards we do not own.
    public static class GpuVendor
    {
        public static string Identify(int vendorId, string vendor, string device)
        {
            // The hardware ID is exact, so names only decide when it is missing.
            if (vendorId == 0x10DE) return "NVIDIA";
            if (vendorId == 0x1002) return "AMD";
            if (vendorId == 0x8086) return "Intel";

            string all = $"{vendor} {device}";
            bool Has(string part) => all.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("NVIDIA") || Has("GeForce")) return "NVIDIA";
            if (Has("Intel")) return "Intel";
            // Never search for "ATI" anywhere in the text: "Corporation" contains it.
            if (Has("AMD") || Has("Radeon") || Has("Advanced Micro") || all.StartsWith("ATI", StringComparison.OrdinalIgnoreCase)) return "AMD";
            return string.IsNullOrEmpty(vendor) ? "Other" : vendor;
        }
    }
}
