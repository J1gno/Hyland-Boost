// Run: dotnet run --project tests/GpuVendorCheck
// Needs no game install. Fails if a graphics card is given the wrong brand.
using System;
using HylandBoost.Core;

var cases = new (int Id, string Vendor, string Device, string Expected)[]
{
    (0x10DE, "NVIDIA", "NVIDIA GeForce RTX 4070", "NVIDIA"),
    (0x10DE, "NVIDIA Corporation", "Quadro P2000", "NVIDIA"),
    (0x1002, "ATI", "AMD Radeon RX 6600", "AMD"),
    (0x1002, "ATI Technologies Inc.", "AMD Radeon(TM) Graphics", "AMD"),
    (0x8086, "Intel", "Intel(R) UHD Graphics 630", "Intel"),
    (0x8086, "Intel Corporation", "Intel(R) Iris(R) Xe Graphics", "Intel"),
    (0x8086, "Intel Corporation", "Intel(R) Arc(TM) A770 Graphics", "Intel"),
    // No usable ID: the names have to be enough.
    (0, "NVIDIA Corporation", "", "NVIDIA"),
    (0, "Advanced Micro Devices, Inc.", "", "AMD"),
    (0, "ATI Technologies Inc.", "", "AMD"),
    (0, "Intel Corporation", "", "Intel"),
    (0, "", "NVIDIA GeForce GTX 1060", "NVIDIA"),
    (0, "", "AMD Radeon RX 580", "AMD"),
    (0, null, null, "Other"),
    (0x1414, "Microsoft Corporation", "Microsoft Basic Render Driver", "Microsoft Corporation"),
};

int failures = 0;
foreach (var c in cases)
{
    string actual = GpuVendor.Identify(c.Id, c.Vendor, c.Device);
    if (actual == c.Expected) continue;
    Console.WriteLine($"FAIL {c.Vendor} / {c.Device}: got {actual}, expected {c.Expected}");
    failures++;
}
Console.WriteLine(failures == 0 ? "PASS" : $"{failures} failure(s)");
return failures == 0 ? 0 : 1;
