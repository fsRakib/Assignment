namespace Ledger.Api.Features.Catalog;

public record CreateBranchRequest(string? Name);
public record BranchResponse(Guid Id, string Name, int Code);

public record CreateCourseRequest(string? Name, long? Fee);
public record CreateProgramRequest(string? Name, List<CreateCourseRequest>? Courses);
public record CourseResponse(Guid Id, string Name, long Fee);
public record ProgramResponse(Guid Id, string Name, List<CourseResponse> Courses);

public record UpdateCourseFeeRequest(long? Fee);
