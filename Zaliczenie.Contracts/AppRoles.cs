namespace Zaliczenie.Contracts;

public static class AppRoles
{
    public const string Resident = "resident";
    public const string Operator = "operator";
    public const string Officer = "officer";
    public const string Admin = "admin";
    public static readonly string[] Manageable = [Operator, Officer, Admin];
}
