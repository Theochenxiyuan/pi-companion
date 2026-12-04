using System.IO;
using System.IO.Pipes;

namespace PiCompanion.Desktop.Activation;

internal static class ActivationPipeClient
{
    public static bool TryActivateExisting(TimeSpan timeout)
    {
        var timeoutMilliseconds = Math.Clamp((int)timeout.TotalMilliseconds, 1, 30_000);

        try
        {
            using var pipe = new NamedPipeClientStream(
                ".",
                ActivationPipeName.ForCurrentUser(),
                PipeDirection.Out,
                PipeOptions.None);
            pipe.Connect(timeoutMilliseconds);
            pipe.WriteByte(1);
            pipe.Flush();
            return true;
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
