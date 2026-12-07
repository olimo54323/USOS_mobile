using System.Text;

namespace UsosMobile.Api.OAuth;

/// <summary>
/// Kodowanie procentowe według RFC 5849 §3.6 (oparte na RFC 3986): bez zmian zostają tylko litery ASCII,
/// cyfry i znaki <c>- . _ ~</c>; wszystko inne idzie jako bajty UTF-8 w postaci <c>%XX</c> z wielkimi literami.
/// </summary>
/// <remarks>
/// Podpis liczy się z zakodowanego tekstu, więc każda różnica (np. spacja jako <c>+</c> zamiast <c>%20</c>,
/// małe litery w <c>%2f</c>) daje inny podpis i odpowiedź 401. Dlatego własna implementacja zamiast
/// <see cref="System.Net.WebUtility.UrlEncode(string)"/>, które koduje spację jako <c>+</c>.
/// </remarks>
public static class PercentEncoding
{
    private const string HexDigits = "0123456789ABCDEF";

    /// <summary>Koduje tekst do postaci używanej w podpisie i nagłówku OAuth.</summary>
    /// <param name="value">Tekst do zakodowania.</param>
    public static string Encode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var builder = new StringBuilder(value.Length * 3);
        foreach (var b in Encoding.UTF8.GetBytes(value))
        {
            if (IsUnreserved(b))
            {
                builder.Append((char)b);
            }
            else
            {
                builder.Append('%').Append(HexDigits[b >> 4]).Append(HexDigits[b & 0x0F]);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Dekoduje wartość z adresu lub ciała formularza (<c>application/x-www-form-urlencoded</c>):
    /// <c>+</c> oznacza spację, <c>%XX</c> – bajt UTF-8.
    /// </summary>
    /// <param name="value">Zakodowany tekst.</param>
    public static string DecodeForm(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Uri.UnescapeDataString(value.Replace('+', ' '));
    }

    private static bool IsUnreserved(byte b) =>
        b is >= (byte)'A' and <= (byte)'Z'
            or >= (byte)'a' and <= (byte)'z'
            or >= (byte)'0' and <= (byte)'9'
            or (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~';
}
