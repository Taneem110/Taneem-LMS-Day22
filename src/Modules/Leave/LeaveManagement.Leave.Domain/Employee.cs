namespace LeaveManagement.Leave.Domain;

public class Employee
{
    public Guid    Id           { get; init; }
    public string  Email        { get; init; } = "";
    public string  PasswordHash { get; init; } = "";
    public string  Name         { get; init; } = "";
    public string  Role         { get; init; } = "Employee";
    public string  Department   { get; init; } = "";
    public Guid?   ManagerId    { get; init; }   // null = top of hierarchy
    public string  Gender       { get; init; } = "Other"; // Male | Female | Other
}
