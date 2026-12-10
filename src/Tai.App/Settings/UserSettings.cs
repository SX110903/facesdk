using Tai.Core.Informes;
using Tai.Core.Roles;

namespace Tai.App.Settings;

/// <summary>Lo que Tai recuerda entre usos: la plantilla del rol y quién firma los informes.</summary>
internal sealed record UserSettings(RoleTemplate Template, string Agent, string Requester, string RequesterDepartment)
{
    public static UserSettings Default { get; } = new(RoleTemplate.Default, "", "", TiReport.RequesterDepartment);
}
