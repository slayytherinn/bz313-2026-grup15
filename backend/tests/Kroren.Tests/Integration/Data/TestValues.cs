using Kroren.Api.Data.Entities;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Veri testlerinde ortak örnek değerler. Her test kendi masa numarasını verir; QR anahtarı numaradan üretilir.
/// </summary>
internal static class TestValues
{
    /// <summary>Testlere özgü 22 karakterlik QR anahtarı: "test-qr-anahtari-" (17) + 5 rakam.</summary>
    public static string QrKey(int n) => $"test-qr-anahtari-{n:D5}";

    /// <summary>Verilen numarayla aktif masa.</summary>
    public static DiningTable Table(int no) => new() { No = no, QrKey = QrKey(no) };
}
