using System.Globalization;
using System.Text;

namespace CcmWeb.Helpers;

/// <summary>
/// Builds the EMVCo/VietQR payload a banking app scans (design.md 6.10, requirements.md GĐ2). The
/// payload is assembled locally - no bank API - so the page can draw the QR in the browser with
/// <c>qrcode.min.js</c> and also print the same facts as plain text.
/// </summary>
public static class VietQr
{
    /// <summary>
    /// Field 38 (NAPAS 247) carries the bank BIN and the account number; field 54 the amount in whole
    /// VND; field 62 the transfer content (the invoice number). The last four characters are the CRC.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not a positive whole number.</exception>
    public static string BuildPayload(string bankBin, string accountNumber, decimal amount, string content)
    {
        if (string.IsNullOrWhiteSpace(bankBin) || bankBin.Length != 6)
            throw new ArgumentException("A 6-digit NAPAS bank BIN is required.", nameof(bankBin));
        if (string.IsNullOrWhiteSpace(accountNumber))
            throw new ArgumentException("An account number is required.", nameof(accountNumber));
        if (amount <= 0 || amount != decimal.Truncate(amount))
            throw new ArgumentOutOfRangeException(nameof(amount), "The amount must be a positive whole number of VND.");

        var beneficiary = Field("00", bankBin) + Field("01", accountNumber);
        var merchantAccount = Field("00", "A000000727")
                            + Field("01", beneficiary)
                            + Field("02", "QRIBFTTA");

        var payload = "000201"
                    + "010212"
                    + Field("38", merchantAccount)
                    + "5303704"
                    + Field("54", amount.ToString("0", CultureInfo.InvariantCulture))
                    + "5802VN"
                    + Field("62", Field("08", SanitiseContent(content)))
                    + "6304";

        return payload + Crc16(payload);
    }

    /// <summary>An EMVCo TLV field: the 2-digit id, the 2-digit length, then the value.</summary>
    private static string Field(string id, string value) =>
        id + value.Length.ToString("00", CultureInfo.InvariantCulture) + value;

    /// <summary>
    /// Banking apps take a short, unaccented reference. Keep letters, digits, space and hyphen,
    /// upper-cased and capped at 25 characters so the payload stays valid.
    /// </summary>
    internal static string SanitiseContent(string? content)
    {
        var builder = new StringBuilder();
        foreach (var ch in (content ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;

            var upper = char.ToUpperInvariant(ch);
            if (char.IsAsciiLetterOrDigit(upper) || upper is ' ' or '-')
                builder.Append(upper);
            if (builder.Length == 25) break;
        }

        return builder.ToString().Trim();
    }

    /// <summary>CRC-16/CCITT-FALSE (polynomial 0x1021, initial 0xFFFF), as EMVCo requires.</summary>
    internal static string Crc16(string data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(data))
        {
            crc ^= (ushort)(b << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
            }
        }

        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }
}
