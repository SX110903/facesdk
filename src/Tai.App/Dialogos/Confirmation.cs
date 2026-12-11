namespace Tai.App.Dialogos;

/// <summary>Una pregunta de seguir o no seguir, con lo que dice cada botón.</summary>
internal sealed record Confirmation(string Title, string Message, string Accept, string Cancel);
