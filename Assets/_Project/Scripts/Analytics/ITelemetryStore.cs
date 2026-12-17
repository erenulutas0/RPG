using System;

namespace Cryptforge.Analytics
{
    // Where serialized lines end up. The log only knows this seam, so tests use an in-memory or failing store.
    public interface ITelemetryStore
    {
        // A human-readable place for the lines (a directory for the file store).
        string Location { get; }

        // Appends complete lines, each ending in '\n'. May throw IOException or UnauthorizedAccessException; the log
        // keeps the lines and retries later. A failure after some of the text's first lines reached the store says how many
        // on the exception (TelemetryAppendFailure), and the log does not hand those lines over again.
        void Append(string text);
    }

    // How many of an append's first lines a store wrote before it failed (docs/80 b1: a batch that crosses a rotation and
    // fails at it). Carried in the exception's Data, so the failure keeps its own type and message; none said means none.
    public static class TelemetryAppendFailure
    {
        public const string LinesWrittenKey = "cryptforge.telemetry.lines_written";

        public static void SetLinesWritten(Exception exception, int lines)
        {
            if (exception == null || lines <= 0)
                return;
            try
            {
                exception.Data[LinesWrittenKey] = lines;
            }
            catch (ArgumentException)
            {
                // An exception whose Data refuses the entry says nothing; the log then retries every line.
            }
            catch (NotSupportedException)
            {
            }
        }

        public static int LinesWritten(Exception exception) =>
            exception != null && exception.Data != null && exception.Data[LinesWrittenKey] is int lines && lines > 0 ? lines : 0;
    }
}
