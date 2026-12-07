
using SIMS.Application.Contracts.Grades;

namespace SIMS.Application.Interfaces.Repositories;

public interface IStudentPublishedGradeRepository
{
    Task<IReadOnlyList<StudentPublishedGradeDto>>
        GetPublishedGradesByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default);
}
