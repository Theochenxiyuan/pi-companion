using System.IO;
using System.IO.Pipes;

namespace PiCompanion.Desktop.Activation;

internal sealed class ActivationPipeServer : IDisposable
{
    private readonly Action _onActivate;
    private readonly Action<Exception>? _onError;
    private readonly CancellationTokenSource _shutdown = new();
    private Task? _listenTask;

    public ActivationPipeServer(
        Action onActivate,
        Action<Exception>? onError = null)
    {
        _onActivate = onActivate;
        _onError = onError;
    }

    public void Start()
    {
        if (_listenTask is not null)
        {
            throw new InvalidOperationException("单实例激活管道已经启动。");
        }

        _listenTask = Task.Run(() => ListenAsync(_shutdown.Token));
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        try
        {
            _listenTask?.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException exception) when (exception.InnerExceptions.All(item => item is OperationCanceledException))
        {
        }

        _shutdown.Dispose();
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var pipe = CreateServer();
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                var buffer = new byte[1];
                var read = await pipe.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read > 0)
                {
                    _onActivate();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _onError?.Invoke(exception);
            }
        }
    }

    private static NamedPipeServerStream CreateServer() => new(
        ActivationPipeName.ForCurrentUser(),
        PipeDirection.In,
        4,
        PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
        64,
        64);
}
