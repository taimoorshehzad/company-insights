using Microsoft.Extensions.Logging;

namespace CompanyInsights.Api.Tests.TestSupport;

/// <summary>
/// An <see cref="ILogger"/> that keeps every message it is given, so a test can assert on what was
/// logged rather than only on what was returned.
/// </summary>
/// <remarks>
/// Used where the log line is part of the behaviour under test. A mapping that silently discards
/// data is a different thing from one that discards it and says why, and only the second leaves an
/// operator able to explain a gap between what a provider sent and what the API returned.
/// </remarks>
internal sealed class RecordingLogger : ILogger
{
    /// <summary>
    /// Every message logged, formatted as it would appear, in order.
    /// </summary>
    public List<string> Messages { get; } = [];

    /// <summary>
    /// Not used; scopes carry nothing these tests assert on.
    /// </summary>
    /// <typeparam name="TState">The scope state type.</typeparam>
    /// <param name="state">The scope state.</param>
    /// <returns>Always <see langword="null"/>.</returns>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <summary>
    /// Always enabled, so nothing under test is filtered out before it is recorded.
    /// </summary>
    /// <param name="logLevel">The level being tested.</param>
    /// <returns>Always <see langword="true"/>.</returns>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <summary>
    /// Formats the entry and records it.
    /// </summary>
    /// <typeparam name="TState">The entry state type.</typeparam>
    /// <param name="logLevel">The entry's level.</param>
    /// <param name="eventId">The entry's event id.</param>
    /// <param name="state">The entry's state.</param>
    /// <param name="exception">Any exception attached to the entry.</param>
    /// <param name="formatter">Renders the entry to text.</param>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Messages.Add(formatter(state, exception));
}
