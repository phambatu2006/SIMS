-- SIMS data audit. Run in SSMS with SIMSDB selected.
-- The script reads data. It does not change data or schema.
SET NOCOUNT ON;

IF DB_NAME() <> N'SIMSDB'
BEGIN
    THROW 50001, N'Select the SIMSDB database before running this script.', 1;
END;

DECLARE @Expected TABLE (TableName sysname PRIMARY KEY);
INSERT INTO @Expected (TableName) VALUES
    (N'Faculty'),
    (N'Major'),
    (N'AdministrativeClass'),
    (N'Student'),
    (N'Lecturer'),
    (N'UserAccount'),
    (N'Course'),
    (N'Semester'),
    (N'RegistrationPeriod'),
    (N'CourseSection'),
    (N'ClassSchedule'),
    (N'Enrollment'),
    (N'GradeComponent'),
    (N'GradeSheet'),
    (N'GradeEntry'),
    (N'ApprovalRecord'),
    (N'GradeChangeHistory'),
    (N'Role'),
    (N'Permission'),
    (N'RolePermission'),
    (N'UserRoleAssignment'),
    (N'UserScopeAssignment'),
    (N'AuditLog'),
    (N'Notification');

SELECT N'A00 — Missing expected tables' AS ResultSet;
SELECT e.TableName AS MissingTable
FROM @Expected AS e
WHERE OBJECT_ID(N'dbo.' + QUOTENAME(e.TableName), N'U') IS NULL
ORDER BY e.TableName;

IF EXISTS (
    SELECT 1 FROM @Expected AS e
    WHERE OBJECT_ID(N'dbo.' + QUOTENAME(e.TableName), N'U') IS NULL
)
    RETURN;

SELECT N'A01 — Actual row counts' AS ResultSet;
SELECT x.TableName, x.TotalRows
FROM (
    SELECT N'Faculty' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Faculty]
    UNION ALL
    SELECT N'Major' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Major]
    UNION ALL
    SELECT N'AdministrativeClass' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[AdministrativeClass]
    UNION ALL
    SELECT N'Student' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Student]
    UNION ALL
    SELECT N'Lecturer' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Lecturer]
    UNION ALL
    SELECT N'UserAccount' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[UserAccount]
    UNION ALL
    SELECT N'Course' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Course]
    UNION ALL
    SELECT N'Semester' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Semester]
    UNION ALL
    SELECT N'RegistrationPeriod' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[RegistrationPeriod]
    UNION ALL
    SELECT N'CourseSection' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[CourseSection]
    UNION ALL
    SELECT N'ClassSchedule' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[ClassSchedule]
    UNION ALL
    SELECT N'Enrollment' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Enrollment]
    UNION ALL
    SELECT N'GradeComponent' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[GradeComponent]
    UNION ALL
    SELECT N'GradeSheet' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[GradeSheet]
    UNION ALL
    SELECT N'GradeEntry' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[GradeEntry]
    UNION ALL
    SELECT N'ApprovalRecord' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[ApprovalRecord]
    UNION ALL
    SELECT N'GradeChangeHistory' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[GradeChangeHistory]
    UNION ALL
    SELECT N'Role' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Role]
    UNION ALL
    SELECT N'Permission' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Permission]
    UNION ALL
    SELECT N'RolePermission' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[RolePermission]
    UNION ALL
    SELECT N'UserRoleAssignment' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[UserRoleAssignment]
    UNION ALL
    SELECT N'UserScopeAssignment' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[UserScopeAssignment]
    UNION ALL
    SELECT N'AuditLog' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[AuditLog]
    UNION ALL
    SELECT N'Notification' AS TableName, COUNT_BIG(*) AS TotalRows FROM dbo.[Notification]
) AS x
ORDER BY x.TableName;

SELECT N'B01 — Actual columns and SQL types' AS ResultSet;
SELECT t.name AS TableName, c.column_id AS ColumnOrder, c.name AS ColumnName,
       ty.name AS SqlType, c.max_length AS MaxLengthBytes, c.precision, c.scale,
       c.is_nullable, c.is_identity
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN @Expected AS e ON e.TableName = t.name
JOIN sys.columns AS c ON c.object_id = t.object_id
JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
WHERE s.name = N'dbo'
ORDER BY t.name, c.column_id;

SELECT N'B02 — Actual foreign keys' AS ResultSet;
SELECT fk.name AS ForeignKeyName, OBJECT_NAME(fkc.parent_object_id) AS SourceTable,
       a.name AS SourceColumn, OBJECT_NAME(fkc.referenced_object_id) AS TargetTable,
       b.name AS TargetColumn, fk.is_disabled, fk.is_not_trusted,
       fk.delete_referential_action_desc AS DeleteAction
FROM sys.foreign_keys AS fk
JOIN sys.foreign_key_columns AS fkc ON fkc.constraint_object_id = fk.object_id
JOIN sys.columns AS a ON a.object_id = fkc.parent_object_id AND a.column_id = fkc.parent_column_id
JOIN sys.columns AS b ON b.object_id = fkc.referenced_object_id AND b.column_id = fkc.referenced_column_id
JOIN @Expected AS e ON e.TableName = OBJECT_NAME(fkc.parent_object_id)
WHERE OBJECT_SCHEMA_NAME(fkc.parent_object_id) = N'dbo'
ORDER BY SourceTable, ForeignKeyName, fkc.constraint_column_id;

SELECT N'B03 — Actual primary keys and unique indexes' AS ResultSet;
SELECT t.name AS TableName, i.name AS IndexName, i.is_primary_key,
       i.is_unique, i.filter_definition, ic.key_ordinal, c.name AS ColumnName
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN @Expected AS e ON e.TableName = t.name
JOIN sys.indexes AS i ON i.object_id = t.object_id
JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE s.name = N'dbo' AND i.is_unique = 1 AND ic.key_ordinal > 0
ORDER BY t.name, i.name, ic.key_ordinal;

SELECT N'C01 — Faculty' AS ResultSet;
SELECT FacultyId, FacultyName
FROM dbo.[Faculty]
ORDER BY FacultyId;

SELECT N'C02 — Major' AS ResultSet;
SELECT MajorId, MajorName, FacultyId
FROM dbo.[Major]
ORDER BY MajorId;

SELECT N'C03 — AdministrativeClass' AS ResultSet;
SELECT ac.ClassId, ac.ClassName, ac.MajorId, m.MajorName, m.FacultyId, f.FacultyName,
       (SELECT COUNT_BIG(*) FROM dbo.Student AS st WHERE st.ClassId = ac.ClassId) AS StudentCount
FROM dbo.AdministrativeClass AS ac
LEFT JOIN dbo.Major AS m ON m.MajorId = ac.MajorId
LEFT JOIN dbo.Faculty AS f ON f.FacultyId = m.FacultyId
ORDER BY ac.ClassName, ac.ClassId;

SELECT N'C04 — Student' AS ResultSet;
SELECT StudentId, StudentCode, FullName, ClassId, Status
FROM dbo.[Student]
ORDER BY StudentId;

SELECT N'C05 — Lecturer' AS ResultSet;
SELECT LecturerId, LecturerCode, FullName, FacultyId, Status
FROM dbo.[Lecturer]
ORDER BY LecturerId;

SELECT N'C06 — UserAccount' AS ResultSet;
SELECT UserId, Username, Status, IsLocked, StudentId, LecturerId, FailedLoginAttempts, LockoutEndUtc
FROM dbo.[UserAccount]
ORDER BY UserId;

SELECT N'C07 — Course' AS ResultSet;
SELECT CourseId, CourseCode, CourseName, Credits
FROM dbo.[Course]
ORDER BY CourseId;

SELECT N'C08 — Semester' AS ResultSet;
SELECT SemesterId, SemesterName, StartDate, EndDate
FROM dbo.[Semester]
ORDER BY SemesterId;

SELECT N'C09 — RegistrationPeriod' AS ResultSet;
SELECT RegistrationPeriodId, SemesterId, PeriodName, StartAt, EndAt, Status
FROM dbo.[RegistrationPeriod]
ORDER BY RegistrationPeriodId;

SELECT N'C10 — CourseSection' AS ResultSet;
SELECT SectionId, SectionCode, CourseId, SemesterId, LecturerId, Capacity, Status
FROM dbo.[CourseSection]
ORDER BY SectionId;

SELECT N'C11 — ClassSchedule' AS ResultSet;
SELECT ScheduleId, SectionId, DayOfWeek, StartTime, EndTime, Room
FROM dbo.[ClassSchedule]
ORDER BY ScheduleId;

SELECT N'C12 — Enrollment' AS ResultSet;
SELECT EnrollmentId, StudentId, SectionId, RegisteredAt, RegistrationStatus
FROM dbo.[Enrollment]
ORDER BY EnrollmentId;

SELECT N'C13 — GradeComponent' AS ResultSet;
SELECT ComponentId, CourseId, ComponentName, Weight, IsRequired
FROM dbo.[GradeComponent]
ORDER BY ComponentId;

SELECT N'C14 — GradeSheet' AS ResultSet;
SELECT GradeSheetId, SectionId, Status, SubmittedAt, ApprovedAt, PublishedAt
FROM dbo.[GradeSheet]
ORDER BY GradeSheetId;

SELECT N'C15 — GradeEntry' AS ResultSet;
SELECT GradeEntryId, GradeSheetId, EnrollmentId, ComponentId, Score, UpdatedAt
FROM dbo.[GradeEntry]
ORDER BY GradeEntryId;

SELECT N'C16 — ApprovalRecord' AS ResultSet;
SELECT ApprovalRecordId, GradeSheetId, DecidedBy, Decision, DecidedAt, CAST(CASE WHEN NULLIF(TRIM(Reason), '') IS NULL THEN 0 ELSE 1 END AS bit) AS HasReason
FROM dbo.[ApprovalRecord]
ORDER BY ApprovalRecordId;

SELECT N'C17 — GradeChangeHistory' AS ResultSet;
SELECT HistoryId, GradeEntryId, ChangedBy, OldScore, NewScore, ChangedAt
FROM dbo.[GradeChangeHistory]
ORDER BY HistoryId;

SELECT N'C18 — Role' AS ResultSet;
SELECT RoleId, RoleName
FROM dbo.[Role]
ORDER BY RoleId;

SELECT N'C19 — Permission' AS ResultSet;
SELECT PermissionId, PermissionCode, PermissionName
FROM dbo.[Permission]
ORDER BY PermissionId;

SELECT N'C20 — RolePermission' AS ResultSet;
SELECT RoleId, PermissionId
FROM dbo.[RolePermission]
ORDER BY RoleId, PermissionId;

SELECT N'C21 — UserRoleAssignment' AS ResultSet;
SELECT AssignmentId, UserId, RoleId, AssignedAt, Status
FROM dbo.[UserRoleAssignment]
ORDER BY AssignmentId;

SELECT N'C22 — UserScopeAssignment' AS ResultSet;
SELECT ScopeAssignmentId, UserId, ScopeType, ScopeReferenceId, ValidFrom, ValidTo
FROM dbo.[UserScopeAssignment]
ORDER BY ScopeAssignmentId;

SELECT N'C23 — AuditLog' AS ResultSet;
SELECT AuditLogId, UserId, Action, EntityType, EntityId, CreatedAt
FROM dbo.[AuditLog]
ORDER BY AuditLogId;

SELECT N'C24 — Notification' AS ResultSet;
SELECT NotificationId, UserId, CreatedAt, IsRead
FROM dbo.[Notification]
ORDER BY NotificationId;

-- D: each empty exception result means no matching row was found.
SELECT N'D01 — Administrative classes or students with missing references' AS ResultSet;
SELECT N'AdministrativeClass' AS EntityName, ac.ClassId AS EntityId,
       N'Major or Faculty missing' AS Finding
FROM dbo.AdministrativeClass AS ac
LEFT JOIN dbo.Major AS m ON m.MajorId = ac.MajorId
LEFT JOIN dbo.Faculty AS f ON f.FacultyId = m.FacultyId
WHERE f.FacultyId IS NULL
UNION ALL
SELECT N'Student', st.StudentId, N'Administrative class missing'
FROM dbo.Student AS st
LEFT JOIN dbo.AdministrativeClass AS ac ON ac.ClassId = st.ClassId
WHERE ac.ClassId IS NULL;

SELECT N'D02 — Invalid dates in terms or registration periods' AS ResultSet;
SELECT N'Semester' AS EntityName, SemesterId AS EntityId
FROM dbo.Semester WHERE EndDate < StartDate
UNION ALL
SELECT N'RegistrationPeriod', RegistrationPeriodId
FROM dbo.RegistrationPeriod WHERE EndAt <= StartAt;

SELECT N'D03 — More than one Open period per semester' AS ResultSet;
SELECT SemesterId, COUNT_BIG(*) AS OpenPeriods
FROM dbo.RegistrationPeriod
WHERE Status = N'Open'
GROUP BY SemesterId
HAVING COUNT_BIG(*) > 1;

SELECT N'D04 — Invalid weekly meetings' AS ResultSet;
SELECT ScheduleId, SectionId, DayOfWeek, StartTime, EndTime, Room
FROM dbo.ClassSchedule
WHERE DayOfWeek NOT BETWEEN 0 AND 6 OR StartTime >= EndTime OR NULLIF(TRIM(Room), N'') IS NULL;

SELECT N'D05 — Potential weekly overlaps by class, room or lecturer in the same semester' AS ResultSet;
SELECT lhs.ScheduleId, rhs.ScheduleId AS OtherScheduleId, ls.SemesterId,
       ls.SectionCode, rs.SectionCode AS OtherSectionCode, lhs.DayOfWeek,
       lhs.StartTime, lhs.EndTime, rhs.StartTime AS OtherStart, rhs.EndTime AS OtherEnd,
       CASE WHEN lhs.SectionId = rhs.SectionId THEN N'Same section'
            WHEN UPPER(TRIM(lhs.Room)) = UPPER(TRIM(rhs.Room)) THEN N'Same room'
            ELSE N'Same lecturer' END AS Finding
FROM dbo.ClassSchedule AS lhs
JOIN dbo.ClassSchedule AS rhs ON lhs.ScheduleId < rhs.ScheduleId
    AND lhs.DayOfWeek = rhs.DayOfWeek AND lhs.StartTime < rhs.EndTime AND rhs.StartTime < lhs.EndTime
JOIN dbo.CourseSection AS ls ON ls.SectionId = lhs.SectionId
JOIN dbo.CourseSection AS rs ON rs.SectionId = rhs.SectionId AND ls.SemesterId = rs.SemesterId
WHERE lhs.SectionId = rhs.SectionId
   OR UPPER(TRIM(lhs.Room)) = UPPER(TRIM(rhs.Room))
   OR ls.LecturerId = rs.LecturerId;

SELECT N'D06 — Duplicate enrollments' AS ResultSet;
SELECT StudentId, SectionId, COUNT_BIG(*) AS EnrollmentCount
FROM dbo.Enrollment GROUP BY StudentId, SectionId HAVING COUNT_BIG(*) > 1;

SELECT N'D07 — Registered students above capacity' AS ResultSet;
SELECT cs.SectionId, cs.SectionCode, cs.Capacity, COUNT_BIG(e.EnrollmentId) AS RegisteredCount
FROM dbo.CourseSection AS cs
LEFT JOIN dbo.Enrollment AS e ON cs.SectionId = e.SectionId AND e.RegistrationStatus = N'Registered'
GROUP BY cs.SectionId, cs.SectionCode, cs.Capacity
HAVING COUNT_BIG(e.EnrollmentId) > cs.Capacity;

SELECT N'D08 — Potential student timetable overlaps for registered sections in the same semester' AS ResultSet;
SELECT a.StudentId, sa.SectionCode, sb.SectionCode AS OtherSectionCode,
       sa.SemesterId, ma.DayOfWeek, ma.StartTime, ma.EndTime,
       mb.StartTime AS OtherStart, mb.EndTime AS OtherEnd
FROM dbo.Enrollment AS a
JOIN dbo.Enrollment AS b ON b.StudentId = a.StudentId AND a.SectionId < b.SectionId
JOIN dbo.CourseSection AS sa ON sa.SectionId = a.SectionId
JOIN dbo.CourseSection AS sb ON sb.SectionId = b.SectionId AND sa.SemesterId = sb.SemesterId
JOIN dbo.ClassSchedule AS ma ON ma.SectionId = a.SectionId
JOIN dbo.ClassSchedule AS mb ON mb.SectionId = b.SectionId AND ma.DayOfWeek = mb.DayOfWeek
    AND ma.StartTime < mb.EndTime AND mb.StartTime < ma.EndTime
WHERE a.RegistrationStatus = N'Registered' AND b.RegistrationStatus = N'Registered';

SELECT N'D09 — Grade entries outside score range or attached to the wrong section or course' AS ResultSet;
SELECT ge.GradeEntryId, ge.GradeSheetId, ge.EnrollmentId, ge.ComponentId, ge.Score
FROM dbo.GradeEntry AS ge
JOIN dbo.GradeSheet AS gs ON gs.GradeSheetId = ge.GradeSheetId
JOIN dbo.Enrollment AS e ON e.EnrollmentId = ge.EnrollmentId
JOIN dbo.CourseSection AS cs ON cs.SectionId = gs.SectionId
JOIN dbo.GradeComponent AS gc ON gc.ComponentId = ge.ComponentId
WHERE ge.Score NOT BETWEEN 0 AND 10 OR gs.SectionId <> e.SectionId OR gc.CourseId <> cs.CourseId;

SELECT N'D10 — Courses with a defined component set and invalid weights' AS ResultSet;
SELECT CourseId, SUM(Weight) AS TotalWeight
FROM dbo.GradeComponent
GROUP BY CourseId
HAVING SUM(Weight) <> 100 OR MIN(Weight) <= 0 OR MAX(Weight) > 100;

SELECT N'D11 — Inconsistent grade-sheet state and dates' AS ResultSet;
SELECT GradeSheetId, SectionId, Status, SubmittedAt, ApprovedAt, PublishedAt
FROM dbo.GradeSheet
WHERE Status NOT IN (N'Draft', N'Submitted', N'Returned', N'Approved', N'Published')
   OR (Status IN (N'Submitted', N'Returned', N'Approved', N'Published') AND SubmittedAt IS NULL)
   OR (Status IN (N'Approved', N'Published') AND ApprovedAt IS NULL)
   OR (Status = N'Published' AND PublishedAt IS NULL)
   OR ApprovedAt < SubmittedAt OR PublishedAt < ApprovedAt;

SELECT N'D12 — Return decisions missing a reason' AS ResultSet;
SELECT ApprovalRecordId, GradeSheetId, DecidedBy, DecidedAt
FROM dbo.ApprovalRecord
WHERE Decision = N'Returned' AND NULLIF(TRIM(Reason), N'') IS NULL;

SELECT N'D13 — Faculty scope with a missing faculty or invalid validity period' AS ResultSet;
SELECT us.ScopeAssignmentId, us.UserId, us.ScopeReferenceId, us.ValidFrom, us.ValidTo
FROM dbo.UserScopeAssignment AS us
LEFT JOIN dbo.Faculty AS f ON f.FacultyId = TRY_CONVERT(int, us.ScopeReferenceId)
WHERE us.ScopeType = N'Faculty'
  AND (f.FacultyId IS NULL OR us.ValidTo <= us.ValidFrom);
