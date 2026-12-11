using Tai.Core.Informes;
using Tai.Core.Roles;

namespace Tai.App.Settings;

/// <summary>
/// Lo que Tai recuerda entre usos: la plantilla del rol, quién firma los informes y quién pide
/// las órdenes de busca y captura, ante qué tribunal y desde dónde.
/// </summary>
internal sealed record UserSettings(
    RoleTemplate Template,
    string Agent,
    string Requester,
    string RequesterDepartment,
    string Prosecutor,
    string Court,
    string SignPlace)
{
    public static UserSettings Default { get; } = new(
        RoleTemplate.Default, "", "", TiReport.RequesterDepartment, "", WarrantRequest.Court, WarrantRequest.SignPlace);
}
