using System.Security.Cryptography;
using System.Text;

namespace MotoMobiNardo.Services;

internal static class HistoryCode
{
    public static string Create() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    public static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code.Trim().ToUpperInvariant())));
}
