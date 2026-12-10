namespace Tai.Core.Roles;

/// <summary>Lo que cambia de un servidor a otro: el nombre del programa y su alcance.</summary>
public sealed record RoleTemplate
{
    private const string DefaultProgram = "FaceSDK";
    private const string DefaultScope = "estatal";

    public static readonly RoleTemplate Default = new(DefaultProgram, DefaultScope);

    public RoleTemplate(string program, string scope)
    {
        Program = OrDefault(ChatText.Clean(program, 30), DefaultProgram);
        Scope = OrDefault(ChatText.Clean(scope, 30), DefaultScope);
    }

    public string Program { get; }

    /// <summary>Se usa en "la base de datos a nivel {Scope}".</summary>
    public string Scope { get; }

    private static string OrDefault(string value, string fallback) => value.Length > 0 ? value : fallback;
}
