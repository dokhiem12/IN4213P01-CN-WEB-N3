namespace StudentLabor.Domain;

public sealed class AcademicFaculty
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class AcademicClass
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid FacultyId { get; init; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }
}
