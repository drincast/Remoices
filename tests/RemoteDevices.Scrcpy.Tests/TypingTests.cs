using System.Text;
using Microsoft.Extensions.Logging;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Scrcpy.Tests;

public sealed class TypingTests
{
    [Theory]
    [InlineData("hola 123 {}~^`\"", true)]
    [InlineData("ñÑáéíóúüçß", true)]
    [InlineData("¿", false)]
    [InlineData("5 €", false)]
    [InlineData("👍", false)]
    [InlineData("я", false)]
    public void Knows_what_android_can_type_with_keys(string text, bool expected) => Assert.Equal(expected, TypedText.HasKeys(text));

    [Fact]
    public void A_text_too_long_for_keys_is_pasted() => Assert.False(TypedText.HasKeys(new string('a', 301)));

    [Fact]
    public async Task Never_writes_to_the_log_what_was_typed()
    {
        const string Output = "[server] INFO: Device: x\n[server] WARN: Could not inject char u+00bf\n[server] ERROR: algo\n";
        var log = new ListLogger();
        await using var output = new ServerOutput(new MemoryStream(Encoding.UTF8.GetBytes(Output)), log);
        await output.Finished;

        Assert.Equal(3, log.Lines.Count);
        Assert.DoesNotContain(log.Lines, line => line.Contains("00bf", StringComparison.Ordinal));
        Assert.Equal("algo", output.Problem);
    }

    private sealed class ListLogger : ILogger
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception));
    }
}
