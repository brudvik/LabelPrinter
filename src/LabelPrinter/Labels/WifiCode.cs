using System.Text;

namespace LabelPrinter;

/// <summary>How a Wi-Fi network is protected, as a phone needs to know it to join.</summary>
public enum WifiSecurity
{
    /// <summary>WPA, WPA2 or WPA3 with a password: nearly every network today.</summary>
    Wpa,

    /// <summary>The old WEP encryption.</summary>
    Wep,

    /// <summary>An open network, no password.</summary>
    None,
}

/// <summary>A Wi-Fi network's details, as a QR code that phones join by scanning.</summary>
public sealed record WifiNetwork(string Name, string Password, WifiSecurity Security = WifiSecurity.Wpa, bool Hidden = false);

/// <summary>
/// The text in a Wi-Fi QR code: <c>WIFI:T:WPA;S:name;P:password;H:true;;</c>, the format phone cameras
/// (iPhone and Android) understand. In names and passwords the characters <c>\ ; , : "</c> are written with a
/// backslash before them, so a password with a semicolon still reads right.
/// </summary>
public static class WifiCode
{
    private const string Prefix = "WIFI:";

    /// <summary>The code's text for a network.</summary>
    public static string Build(WifiNetwork network)
    {
        var sb = new StringBuilder(Prefix);
        sb.Append("T:").Append(network.Security switch { WifiSecurity.Wep => "WEP", WifiSecurity.None => "nopass", _ => "WPA" }).Append(';');
        sb.Append("S:").Append(Escape(network.Name)).Append(';');
        if (network.Security != WifiSecurity.None) sb.Append("P:").Append(Escape(network.Password)).Append(';');
        if (network.Hidden) sb.Append("H:true;");
        return sb.Append(';').ToString();
    }

    /// <summary>True if the text is a Wi-Fi code (it may still lack a name).</summary>
    public static bool IsWifi(string? text) => text?.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Reads a Wi-Fi code's text; null if it is not one. Fields it does not know are ignored.</summary>
    public static WifiNetwork? Parse(string? text)
    {
        if (!IsWifi(text)) return null;
        string name = "", password = "", type = "WPA";
        bool hidden = false;
        foreach (var (key, value) in Fields(text![Prefix.Length..]))
        {
            switch (key.ToUpperInvariant())
            {
                case "S": name = value; break;
                case "P": password = value; break;
                case "T": type = value; break;
                case "H": hidden = value.Equals("true", StringComparison.OrdinalIgnoreCase); break;
            }
        }
        var security = type.ToUpperInvariant() switch
        {
            "WEP" => WifiSecurity.Wep,
            "NOPASS" or "" => WifiSecurity.None,
            _ => WifiSecurity.Wpa, // WPA, WPA2, WPA3, SAE
        };
        return new WifiNetwork(name, security == WifiSecurity.None ? "" : password, security, hidden);
    }

    /// <summary>The <c>K:value;</c> fields, with backslash escapes undone.</summary>
    private static IEnumerable<(string Key, string Value)> Fields(string body)
    {
        var current = new StringBuilder();
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (c == '\\' && i + 1 < body.Length) { current.Append(body[++i]); continue; }
            if (c == ';')
            {
                if (current.Length > 0 && Split(current.ToString()) is { } field) yield return field;
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0 && Split(current.ToString()) is { } last) yield return last;
    }

    private static (string, string)? Split(string field)
    {
        int colon = field.IndexOf(':');
        return colon > 0 ? (field[..colon], field[(colon + 1)..]) : null;
    }

    private static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (c is '\\' or ';' or ',' or ':' or '"') sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }
}
