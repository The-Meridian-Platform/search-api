using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;

namespace MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain;

/// <summary>
/// Syntactic + checksum validation for supported blockchain address formats.
/// Kept in the domain layer on purpose: address validity is a domain invariant.
/// </summary>
internal static class BlockchainAddressCodec
{
    private const string Base58Alphabet = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
    private const string RippleAlphabet = "rpshnaf39wBUDNEGHJKLM4PQRST7VWXYZ2bcdeCg65jkm8oFqi1tuvAxyz";
    private const string Bech32Charset = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";

    private static readonly uint[] Bech32Generator =
        [0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3];

    private const uint Bech32Const = 1;
    private const uint Bech32mConst = 0x2bc830a3;

    private enum Bech32Encoding
    {
        Bech32,
        Bech32m
    }

    public static bool IsEthereum(string address)
    {
        if (address.Length != 42 || !address.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return false;

        for (var i = 2; i < address.Length; i++)
        {
            if (!char.IsAsciiHexDigit(address[i]))
                return false;
        }

        return true;
    }

    public static bool IsTon(string address)
    {
        if (address.Length == 48 &&
            (address.StartsWith("EQ", StringComparison.Ordinal) ||
             address.StartsWith("UQ", StringComparison.Ordinal)))
        {
            return IsTonUserFriendly(address);
        }

        return IsTonRaw(address);
    }

    public static bool IsBitcoin(string address)
    {
        if (address.StartsWith("bc1", StringComparison.OrdinalIgnoreCase))
            return IsSegwit(address, "bc");

        return TryDecodeCheck(address, Base58Alphabet, out var body) &&
               body.Length == 21 &&
               body[0] is 0x00 or 0x05;
    }

    public static bool IsTron(string address)
        => TryDecodeCheck(address, Base58Alphabet, out var body) &&
           body.Length == 21 &&
           body[0] == 0x41;

    public static bool IsLitecoin(string address)
    {
        if (address.StartsWith("ltc1", StringComparison.OrdinalIgnoreCase))
            return IsSegwit(address, "ltc");

        return TryDecodeCheck(address, Base58Alphabet, out var body) &&
               body.Length == 21 &&
               body[0] is 0x30 or 0x32;
    }

    public static bool IsDogecoin(string address)
        => TryDecodeCheck(address, Base58Alphabet, out var body) &&
           body.Length == 21 &&
           body[0] == 0x1E;

    public static bool IsXrp(string address)
        => address.StartsWith('r') &&
           TryDecodeCheck(address, RippleAlphabet, out var body) &&
           body.Length == 21 &&
           body[0] == 0x00;

    public static bool IsCosmos(string address)
        => TryDecodeBech32(address, out var hrp, out var data, out _) &&
           hrp.Equals("cosmos", StringComparison.Ordinal) &&
           data.Length is 32 or 52; // 20-byte or 32-byte account id

    public static bool IsPolkadot(string address)
    {
        // Polkadot uses SS58 with network prefix 0. Prefix 0 = one byte,
        // so a decoded address is 1 (prefix) + 32 (key) + 2 (checksum) = 35 bytes.
        // The Blake2b checksum is intentionally not verified yet.
        return address.Length is 47 or 48 &&
               TryDecode(address, Base58Alphabet, out var data) &&
               data.Length == 35 &&
               data[0] == 0x00;
    }

    public static bool IsSolana(string address, bool allowAmbiguousFormats)
    {
        // Solana keys are arbitrary 32-byte values encoded with Base58.
        // A 32-byte value usually produces 43 or 44 characters; shorter strings
        // appear only when the key has leading zero bytes.
        // In auto-detection mode shorter strings are treated as usernames to
        // avoid false positives; an explicitly selected blockchain type allows them.
        var lengthIsValid = allowAmbiguousFormats
            ? address.Length is >= 32 and <= 44
            : address.Length is 43 or 44;

        return lengthIsValid &&
               TryDecode(address, Base58Alphabet, out var data) &&
               data.Length == 32;
    }

    private static bool IsSegwit(string address, string expectedHrp)
    {
        if (!TryDecodeBech32(address, out var hrp, out var data, out var encoding))
            return false;

        if (!hrp.Equals(expectedHrp, StringComparison.Ordinal) || data.Length == 0)
            return false;

        var version = data[0];
        if (version > 16)
            return false;

        if (!TryConvertBits(data.AsSpan(1), 5, 8, false, out var program))
            return false;

        return version == 0
            ? encoding == Bech32Encoding.Bech32 && program.Length is 20 or 32
            : encoding == Bech32Encoding.Bech32m && program.Length is 2 or 20 or 32;
    }

    private static bool IsTonUserFriendly(string address)
    {
        var normalized = address.Replace('-', '+').Replace('_', '/');
        var padding = (4 - normalized.Length % 4) % 4;
        normalized = normalized.PadRight(normalized.Length + padding, '=');

        byte[] data;
        try
        {
            data = Convert.FromBase64String(normalized);
        }
        catch (FormatException)
        {
            return false;
        }

        if (data.Length != 36)
            return false;

        // 0x11 - bounceable, 0x51 - non-bounceable.
        if (data[0] is not (0x11 or 0x51))
            return false;

        // Workchain 0 (basechain) or -1 (masterchain).
        if (data[1] is not (0x00 or 0xFF))
            return false;

        var expected = (ushort)((data[34] << 8) | data[35]);
        return Crc16(data.AsSpan(0, 34)) == expected;
    }

    private static bool IsTonRaw(string address)
    {
        var colon = address.IndexOf(':');
        if (colon <= 0 || colon != address.LastIndexOf(':'))
            return false;

        if (!int.TryParse(address.AsSpan(0, colon), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var workchain) ||
            workchain is < -128 or > 127)
        {
            return false;
        }

        var account = address.AsSpan(colon + 1);
        return account.Length == 64 && account.IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;
    }

    private static bool TryDecodeCheck(string input, string alphabet, out byte[] payload)
    {
        payload = [];

        if (!TryDecode(input, alphabet, out var data) || data.Length < 5)
            return false;

        var body = data.AsSpan(0, data.Length - 4);
        var checksum = data.AsSpan(data.Length - 4);

        var hash = SHA256.HashData(SHA256.HashData(body));
        if (!CryptographicOperations.FixedTimeEquals(hash.AsSpan(0, 4), checksum))
            return false;

        payload = body.ToArray();
        return true;
    }

    private static bool TryDecode(string input, string alphabet, out byte[] decoded)
    {
        decoded = [];

        if (string.IsNullOrEmpty(input))
            return false;

        var value = BigInteger.Zero;

        foreach (var character in input)
        {
            var index = alphabet.IndexOf(character);
            if (index < 0)
                return false;

            value = value * 58 + index;
        }

        var bytes = value.IsZero
            ? []
            : value.ToByteArray(isUnsigned: true, isBigEndian: true);

        var leadingZeros = 0;
        while (leadingZeros < input.Length && input[leadingZeros] == alphabet[0])
            leadingZeros++;

        decoded = new byte[leadingZeros + bytes.Length];
        bytes.CopyTo(decoded, leadingZeros);

        return true;
    }

    private static bool TryDecodeBech32(
        string input,
        out string hrp,
        out byte[] data,
        out Bech32Encoding encoding)
    {
        hrp = string.Empty;
        data = [];
        encoding = Bech32Encoding.Bech32;

        if (string.IsNullOrEmpty(input) || input.Length > 90)
            return false;

        var hasLower = false;
        var hasUpper = false;

        foreach (var character in input)
        {
            if (character is >= 'a' and <= 'z')
                hasLower = true;
            else if (character is >= 'A' and <= 'Z')
                hasUpper = true;
        }

        if (hasLower && hasUpper)
            return false;

        var value = input.ToLowerInvariant();
        var separator = value.LastIndexOf('1');

        if (separator < 1 || separator + 7 > value.Length)
            return false;

        hrp = value[..separator];

        foreach (var character in hrp)
        {
            if (character is < (char)33 or > (char)126)
                return false;
        }

        var dataLength = value.Length - separator - 1;
        var values = new byte[dataLength];

        for (var i = 0; i < dataLength; i++)
        {
            var index = Bech32Charset.IndexOf(value[separator + 1 + i]);
            if (index < 0)
                return false;

            values[i] = (byte)index;
        }

        var expanded = ExpandHrp(hrp);
        var combined = new byte[expanded.Length + values.Length];
        expanded.CopyTo(combined, 0);
        values.CopyTo(combined, expanded.Length);

        var polymod = Polymod(combined);

        if (polymod == Bech32Const)
            encoding = Bech32Encoding.Bech32;
        else if (polymod == Bech32mConst)
            encoding = Bech32Encoding.Bech32m;
        else
            return false;

        data = values[..^6];
        return true;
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

    private static uint Polymod(ReadOnlySpan<byte> values)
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

    private static bool TryConvertBits(
        ReadOnlySpan<byte> data,
        int fromBits,
        int toBits,
        bool pad,
        out byte[] result)
    {
        var accumulator = 0;
        var bits = 0;
        var maxValue = (1 << toBits) - 1;
        var maxAccumulator = (1 << (fromBits + toBits - 1)) - 1;
        var output = new List<byte>((data.Length * fromBits + toBits - 1) / toBits);

        foreach (var value in data)
        {
            if ((value >> fromBits) != 0)
            {
                result = [];
                return false;
            }

            accumulator = ((accumulator << fromBits) | value) & maxAccumulator;
            bits += fromBits;

            while (bits >= toBits)
            {
                bits -= toBits;
                output.Add((byte)((accumulator >> bits) & maxValue));
            }
        }

        if (pad)
        {
            if (bits > 0)
                output.Add((byte)((accumulator << (toBits - bits)) & maxValue));
        }
        else if (bits >= fromBits || ((accumulator << (toBits - bits)) & maxValue) != 0)
        {
            result = [];
            return false;
        }

        result = output.ToArray();
        return true;
    }

    private static ushort Crc16(ReadOnlySpan<byte> data)
    {
        var crc = 0;

        foreach (var value in data)
        {
            crc ^= (ushort)(value << 8);

            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 0x8000) != 0
                    ? (ushort)((crc << 1) ^ 0x1021)
                    : (ushort)(crc << 1);
            }
        }

        return (ushort)crc;
    }
}
