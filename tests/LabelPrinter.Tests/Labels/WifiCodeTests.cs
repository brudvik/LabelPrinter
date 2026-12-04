namespace LabelPrinter.Tests;

/// <summary>The Wi-Fi QR code's text: built as phones read it, special characters escaped, and read back.</summary>
public class WifiCodeTests
{
    [Fact]
    public void A_wpa_network_is_written_as_phones_read_it()
    {
        Assert.Equal("WIFI:T:WPA;S:Hjemme;P:hemmelig123;;", WifiCode.Build(new WifiNetwork("Hjemme", "hemmelig123")));
    }

    [Fact]
    public void An_open_network_has_no_password_and_a_hidden_one_says_so()
    {
        Assert.Equal("WIFI:T:nopass;S:Kafé;;", WifiCode.Build(new WifiNetwork("Kafé", "ignored", WifiSecurity.None)));
        Assert.Equal("WIFI:T:WEP;S:Old;P:abc;H:true;;", WifiCode.Build(new WifiNetwork("Old", "abc", WifiSecurity.Wep, Hidden: true)));
    }

    [Fact]
    public void Special_characters_are_escaped_and_read_back()
    {
        var network = new WifiNetwork(@"My;Net:work", @"pa\ss,""word""");
        string code = WifiCode.Build(network);
        Assert.Equal(@"WIFI:T:WPA;S:My\;Net\:work;P:pa\\ss\,\""word\"";;", code);
        Assert.Equal(network, WifiCode.Parse(code));
    }

    [Theory]
    [InlineData("WIFI:S:Home;T:WPA2;P:x;;", "Home", "x", WifiSecurity.Wpa, false)]   // fields in any order, WPA2
    [InlineData("wifi:T:nopass;S:Open;H:TRUE;;", "Open", "", WifiSecurity.None, true)]
    [InlineData("WIFI:T:WEP;S:A;P:b", "A", "b", WifiSecurity.Wep, false)]           // without the closing ;;
    public void Codes_written_by_others_are_read(string code, string name, string password, WifiSecurity security, bool hidden)
    {
        Assert.Equal(new WifiNetwork(name, password, security, hidden), WifiCode.Parse(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com")]
    public void Other_text_is_not_a_wifi_code(string? text)
    {
        Assert.False(WifiCode.IsWifi(text));
        Assert.Null(WifiCode.Parse(text));
    }

    [Fact]
    public void The_built_in_wifi_template_is_a_valid_wifi_code()
    {
        var wifi = TemplateLibrary.BuiltIn().Single(t => t.Id == "builtin:wifi");
        Assert.NotNull(WifiCode.Parse(wifi.Document!.MainCode!.Data));
    }
}
