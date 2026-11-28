using System.Globalization;
using Microsoft.Extensions.Logging;

namespace SportEvents.Core.Infrastructure;

/// <summary>
/// Провайдер журналювання, що записує події у текстовий файл у форматі час, рівень, категорія та повідомлення.
/// </summary>
public sealed class SimpleFileLoggerProvider : ILoggerProvider
{
    private readonly string _filePath;
    private readonly Lock _syncRoot = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="SimpleFileLoggerProvider"/> class.
    /// Ініціалізує файловий провайдер логування.
    /// </summary>
    /// <param name="filePath">Шлях до файлу журналу.</param>
    public SimpleFileLoggerProvider(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;

        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName)
    {
        return new FileLogger(categoryName, _filePath, _syncRoot);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    private sealed class FileLogger(string categoryName, string filePath, Lock syncRoot) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Information;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            ArgumentNullException.ThrowIfNull(formatter);

            string message = formatter(state, exception);
            string scenario = string.IsNullOrWhiteSpace(eventId.Name) ? categoryName : eventId.Name;
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0:yyyy-MM-dd HH:mm:ss} | {1,-11} | {2,-14} | {3}",
                DateTimeOffset.Now,
                logLevel,
                scenario,
                message);

            if (exception is not null)
            {
                line = $"{line} | Exception: {exception.GetType().Name}: {exception.Message}";
            }

            lock (syncRoot)
            {
                File.AppendAllText(filePath, line + Environment.NewLine);
            }
        }
    }
}
