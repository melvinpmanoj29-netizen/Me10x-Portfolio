using System.Text.RegularExpressions;

namespace Portfolio.Api.Admin;

public static class SocialDestination
{
    public static bool IsValid(string platform, string? input)
    {
        var value = input?.Trim();
        if (string.IsNullOrEmpty(value)) return true;
        if (value.Length > 2048 || Regex.IsMatch(value, @"%0[ad]|[\r\n\t\\]", RegexOptions.IgnoreCase)) return false;
        var kind = Regex.Replace(platform.ToLowerInvariant(), @"[\s_-]", "");
        if (kind is "email" or "mail")
        {
            var address = Regex.Replace(value, "^mailto:", "", RegexOptions.IgnoreCase);
            return address.Length <= 254 && Regex.IsMatch(address.ToLowerInvariant(),
                @"^[a-z0-9_+'-]+(?:\.[a-z0-9_+'-]+)*@(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,}$", RegexOptions.NonBacktracking);
        }
        var phone = kind is "phone" or "telephone" or "tel" or "mobile";
        var whatsapp = kind is "whatsapp" or "whatsappbusiness";
        if (phone || whatsapp)
        {
            var number = phone ? Regex.Replace(value, "^tel:", "", RegexOptions.IgnoreCase) : value;
            if (Regex.IsMatch(number, @"^\+?[0-9 ().-]+$"))
            {
                var digits = Regex.Replace(number, "[^0-9]", "");
                return digits.Length is >= 7 and <= 15 && (!whatsapp || !digits.StartsWith('0'));
            }
            if (phone) return false;
        }
        if (!Regex.IsMatch(value, @"^https://[^/?#@\s]+(?:[/?#][^\s]*)?$", RegexOptions.IgnoreCase) ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.UserInfo.Length != 0 || uri.Host.Length == 0) return false;
        return !whatsapp || (uri.IsDefaultPort && (uri.Host is "wa.me" or "whatsapp.com" ||
            uri.Host.EndsWith(".whatsapp.com", StringComparison.OrdinalIgnoreCase)));
    }
}
