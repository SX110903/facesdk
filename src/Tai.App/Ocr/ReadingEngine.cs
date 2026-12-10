using Tai.Core.Ocr;

namespace Tai.App.Ocr;

/// <summary>
/// El motor de lectura, cargado en segundo plano para que la ventana abra al instante. Si no
/// se puede cargar, el fallo llega como <see cref="EngineUnavailableException"/> con el mensaje
/// que hay que enseñar al usuario, sea cual sea la excepción original del motor.
/// </summary>
internal sealed class ReadingEngine(Func<ITextRecognizer> load) : IDisposable
{
    private readonly Lazy<Task<ITextRecognizer>> _recognizer = new(() => Task.Run(load));

    public async Task<ITextRecognizer> GetAsync()
    {
        try
        {
            return await _recognizer.Value.ConfigureAwait(false);
        }
        catch (Exception e)
        {
            throw new EngineUnavailableException(e.Message, e);
        }
    }

    /// <summary>Si el motor llegó a cargar, se libera; si sigue cargando o falló, no hay nada que soltar.</summary>
    public void Dispose()
    {
        if (_recognizer.IsValueCreated && _recognizer.Value.Status == TaskStatus.RanToCompletion)
        {
            (_recognizer.Value.Result as IDisposable)?.Dispose();
        }
    }

    /// <summary>Para el informe de diagnóstico: listo, cargando o por qué no está.</summary>
    public string Status
    {
        get
        {
            if (!_recognizer.IsValueCreated)
            {
                return "sin cargar";
            }

            var task = _recognizer.Value;
            return task.Status switch
            {
                TaskStatus.RanToCompletion => "listo",
                TaskStatus.Faulted => "no disponible. " + task.Exception?.GetBaseException().Message,
                _ => "cargando",
            };
        }
    }
}

internal sealed class EngineUnavailableException(string message, Exception inner) : Exception(message, inner);
