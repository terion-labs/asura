using System.Text;

namespace Asura.Terminal.Tests;

public sealed class TerminalProgramStatusProtocolTests
{
    [Fact]
    public void Reports_accept_extensions_unpadded_text_duplicate_keys_and_malformed_pairs()
    {
        var report = Parse("no-pair::unrecognized=1:state=idle:state = blocked :kind=question:app=claude-code"
            + ":title=VGVzdA:msg=SGk=:progress=42:id=one/2_ab.+-");

        Assert.Equal(new TerminalProgramReport("one/2_ab.+-", "blocked", "question", 42, "claude-code", "Test", "Hi"), report);
    }

    [Fact]
    public void Only_the_applicable_fields_survive()
    {
        Assert.Equal(new TerminalProgramReport(string.Empty, "idle", null, null, null, null, null),
            Parse("state=idle:kind=auth:progress=22:app=bad/app"));
        Assert.Equal(new TerminalProgramReport(string.Empty, "working", null, null, null, null, null),
            Parse("state=working:kind=auth:progress=101"));
        Assert.Equal(new TerminalProgramReport(string.Empty, "blocked", null, 0, null, null, null),
            Parse("state=blocked:kind=other:progress=0"));
        Assert.Equal(100, Parse("state=working:progress=100")?.Progress);
    }

    [Theory]
    [InlineData("?")]
    [InlineData("app=codex")]
    [InlineData("state=unsupported")]
    [InlineData("state=error:state=unknown")]
    [InlineData("state=done:id=")]
    [InlineData("state=done:id=//")]
    [InlineData("state=done:id=abc/")]
    [InlineData("state=done:id=bad,id")]
    [InlineData("state=done:id=first/second third")]
    [InlineData("state=done:id=a/b/c/d/e/f/g/h/i")]
    [InlineData("state=done:abcdefghijklmnopq=value")]
    [InlineData("state=done:msg=!!!!")]
    [InlineData("state=done:msg=A")]
    [InlineData("state=done:msg=AAA===:msg=SGk")]
    [InlineData("state=done:title=SGk==")]
    [InlineData("state=done:title=YQ=")]
    [InlineData("state=done:msg=/w==")]
    [InlineData("state=clear:msg=AA==")]
    [InlineData("state=done:msg=Cg==")]
    [InlineData("state=done:title=fw==")]
    [InlineData("state=done:title=wp8=")]
    public void Rejects_the_entire_invalid_report(string payload) => Assert.Null(Parse(payload));

    [Fact]
    public void Text_is_plain_utf8_without_direction_overrides_or_line_breaks()
    {
        const string message = "<b>\u200b界🚀\u202e\u2028\u2029</b>";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(message));
        Assert.Equal("<b>界🚀</b>", Parse($"state=done:msg={encoded}")?.Message);
    }

    [Fact]
    public void Report_limits_are_measured_in_bytes()
    {
        var name = new string('x', 32);
        var path = string.Join('/', Enumerable.Repeat(new string('x', 15), 8)) + "y";
        var message = new string('a', 2048);
        var title = new string('t', 192);
        var payload = $"state=working:app={name}:id={path}:abcdefghijklmnop=ignored"
            + $":msg={Encode(message)}:title={Encode(title)}:ext=";
        payload = payload.PadRight(4088, 'a');

        var result = Parse(payload);
        Assert.NotNull(result);
        Assert.Equal(path, result.Id);
        Assert.Equal(title, result.Title);
        Assert.Equal(message, result.Message);
        Assert.Equal(name, result.App);
        Assert.Null(Parse(payload + "a"));
        Assert.Null(Parse($"state=done:app={name}x:app=small"));
        Assert.Null(Parse($"state=done:id={name}x"));
        Assert.Null(Parse($"state=done:id={path}x"));
        Assert.Null(Parse($"state=done:title={Encode(title + "a")}"));
        Assert.Null(Parse($"state=done:msg={Encode(message + "a")}"));
        Assert.Null(Parse($"state=done:msg={Encode(message + "aa")}"));
    }

    private static string Encode(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));

    private static TerminalProgramReport? Parse(string payload) =>
        TerminalProgramStatusProtocol.Parse(Encoding.UTF8.GetBytes(payload));
}
