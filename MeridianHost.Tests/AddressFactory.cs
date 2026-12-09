using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace MeridianHost.Tests;

/// <summary>
/// Independent encoders used only to build fixed test vectors.
/// They intentionally live in the test project, not in production code.
/// </summary>
internal static class AddressFactory
{
    private const string Base58Alphabet = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
    private const string RippleAlphabet = "rpshnaf39wBUDNEGHJKLM4PQRST7VWXYZ2bcdeCg65jkm8oFqi1tuvAxyz";
    private const string Bech32Charset = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";

    private static readonly uint[] Bech32Generator =
        [0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3];

    public static string Base58Check(byte version, byte[] payload, string alphabet = Base58Alphabet)
    {
        var body = new byte[1 + payload.Length];
        body[0] = version;
        payload.CopyTo(body, 1);

        var checksum = SHA256.HashData(SHA256.HashData(body))[..4];
        return Base58Encode([..body, ..checksum], alphabet);
    }

    public static string RippleBase58Check(byte version, byte[] payload)
        => Base58Check(version, payload, RippleAlphabet);

    public static string Base58Encode(byte[] data, string alphabet = Base58Alphabet)
    {
        var value = new BigInteger(data, isUnsigned: true, isBigEndian: true);
        var builder = new StringBuilder();

        while (value > BigInteger.Zero)
        {
            value = BigInteger.DivRem(value, 58, out var remainder);
            builder.Insert(0, alphabet[(int)remainder]);
        }

        var leadingZeros = data.TakeWhile(b => b == 0).Count();
        return new string(alphabet[0], leadingZeros) + builder;
    }

    public static string Bech32(string hrp, byte[] payload, bool bech32m = false)
    {
        var data = ConvertBits(payload, 8, 5, true);
        var values = ExpandHrp(hrp).Concat(data).Concat(new byte[6]).ToArray();

        var polymod = Polymod(values) ^ (bech32m ? 0x2bc830a3u : 1u);
        var checksum = new byte[6];

        for (var i = 0; i < 6; i++)
            checksum[i] = (byte)((polymod >> (5 * (5 - i))) & 31);

        return hrp + "1" + string.Concat(data.Concat(checksum).Select(value => Bech32Charset[value]));
    }

    private static byte[] ConvertBits(byte[] data, int fromBits, int toBits, bool pad)
    {
        var accumulator = 0;
        var bits = 0;
        var maxValue = (1 << toBits) - 1;
        var maxAccumulator = (1 << (fromBits + toBits - 1)) - 1;
        var output = new List<byte>();

        foreach (var value in data)
        {
            accumulator = ((accumulator << fromBits) | value) & maxAccumulator;
            bits += fromBits;

            while (bits >= toBits)
            {
                bits -= toBits;
                output.Add((byte)((accumulator >> bits) & maxValue));
            }
        }

        if (pad && bits > 0)
            output.Add((byte)((accumulator << (toBits - bits)) & maxValue));

        return output.ToArray();
    }

    private static byte[] ExpandHrp(string hrp)
    {
        var result = new byte[hrp.Length * 2 + 1];

        for (var i = 0; i < hrp.Length; i++)
            result[i] = (byte)(hrp[i] >> 5);

        result[hrp.Length] = 0;

        for (var i = 0; i < hrp.Length; i++)
            result[hrp.Length + 1 + i] = (byte)(hrp[i] & 31);

        return result;
    }

    private static uint Polymod(IEnumerable<byte> values)
    {
        var checksum = 1u;

        foreach (var value in values)
        {
            var top = checksum >> 25;
            checksum = ((checksum & 0x1ffffff) << 5) ^ value;

            for (var i = 0; i < 5; i++)
            {
                if (((top >> i) & 1) != 0)
                    checksum ^= Bech32Generator[i];
            }
        }

        return checksum;
    }
}
