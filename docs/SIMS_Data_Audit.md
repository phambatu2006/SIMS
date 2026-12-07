# SIMS — Tài liệu đối chiếu dữ liệu

**Phạm vi.** Tài liệu bao quát 24 bảng được ánh xạ trong EF Core của SIMS. Các tên bảng, trường và luồng dưới đây được đối chiếu với mã nguồn hiện tại. Lần kết nối tới `SIMSDB` trên `.\SQLEXPRESS` từ phiên kiểm tra này báo lỗi tìm instance, nên số lượng bản ghi và kết quả kiểm tra dữ liệu thực tế chưa được xác nhận.

## 1. Cách sử dụng bộ tài liệu

1. Kết nối SQL Server bằng SSMS, chọn đúng database **SIMSDB**, sau đó mở và chạy `SIMS_Data_Audit.sql`.
2. Đọc các nhóm kết quả theo thứ tự. Nhóm **A** kiểm kê số bản ghi. Nhóm **B** cho biết cấu trúc SQL thật. Nhóm **C** trả danh sách dữ liệu theo từng bảng. Nhóm **D** trả các dòng cần kiểm tra.
3. Ở nhóm D, mỗi truy vấn có tiêu đề riêng. Bảng kết quả rỗng nghĩa là truy vấn đó không tìm thấy dòng khớp điều kiện tại thời điểm chạy. Đây là đối chiếu dữ liệu, không thay cho kiểm thử thao tác và phân quyền trên giao diện.

Script dùng các truy vấn đọc dữ liệu. Danh sách đối chiếu định danh tài khoản bằng ID và tên đăng nhập, bỏ mật khẩu băm, security stamp, email, số điện thoại và nội dung tự do có thể chứa thông tin cá nhân.

## 2. Từ điển dữ liệu theo bảng

**Quy ước.** PK là khóa chính. FK là khóa ngoại. Các quan hệ dùng trường tham chiếu trong mô hình. Kiểu dữ liệu SQL, độ dài, khả năng nhận NULL và cấu hình khóa của database đang chạy xem ở nhóm B.

### 2.1 Tổ chức và hồ sơ

| Bảng | Khóa và quan hệ | Các trường nghiệp vụ còn lại |
|---|---|---|
| `Faculty` | PK `FacultyId` | `FacultyName` — tên khoa. |
| `Major` | PK `MajorId`; FK `FacultyId → Faculty` | `MajorName` — tên ngành. |
| `AdministrativeClass` | PK `ClassId`; FK `MajorId → Major` | `ClassName` — mã hoặc tên lớp hiển thị. Khoa được tra qua ngành, số sinh viên được đếm theo `Student.ClassId`. |
| `Student` | PK `StudentId`; FK `ClassId → AdministrativeClass` | `StudentCode`, `FullName`, `Email`, `Phone`, `Status`. |
| `Lecturer` | PK `LecturerId`; FK `FacultyId → Faculty` | `LecturerCode`, `FullName`, `Email`, `Status`. |
| `UserAccount` | PK `UserId`; FK tùy chọn `StudentId → Student`, `LecturerId → Lecturer` | `Username`, `PasswordHash`, `Status`, `IsLocked`, `SecurityStamp`, `FailedLoginAttempts`, `LockoutEndUtc`. |

### 2.2 Môn học, lịch và đăng ký

| Bảng | Khóa và quan hệ | Các trường nghiệp vụ còn lại |
|---|---|---|
| `Course` | PK `CourseId` | `CourseCode`, `CourseName`, `Credits`. |
| `Semester` | PK `SemesterId` | `SemesterName`, `StartDate`, `EndDate`. |
| `RegistrationPeriod` | PK `RegistrationPeriodId`; FK `SemesterId → Semester` | `PeriodName`, `StartAt`, `EndAt`, `Status`. |
| `CourseSection` | PK `SectionId`; FK `CourseId → Course`, `SemesterId → Semester`, `LecturerId → Lecturer` | `SectionCode`, `Capacity`, `Status`. |
| `ClassSchedule` | PK `ScheduleId`; FK `SectionId → CourseSection` | `DayOfWeek`, `StartTime`, `EndTime`, `Room`. Một lớp học phần có thể có nhiều buổi trong tuần. |
| `Enrollment` | PK `EnrollmentId`; FK `StudentId → Student`, `SectionId → CourseSection` | `RegisteredAt`, `RegistrationStatus`. Cặp sinh viên và lớp học phần là khóa nghiệp vụ. |

### 2.3 Điểm và lịch sử xét duyệt

| Bảng | Khóa và quan hệ | Các trường nghiệp vụ còn lại |
|---|---|---|
| `GradeComponent` | PK `ComponentId`; FK `CourseId → Course` | `ComponentName`, `Weight`, `IsRequired`. |
| `GradeSheet` | PK `GradeSheetId`; FK `SectionId → CourseSection` | `Status`, `SubmittedAt`, `ApprovedAt`, `PublishedAt`, `RowVersion`. Quan hệ bảng điểm và lớp học phần là 1–1 trong EF Core. |
| `GradeEntry` | PK `GradeEntryId`; FK `GradeSheetId → GradeSheet`, `EnrollmentId → Enrollment`, `ComponentId → GradeComponent` | `Score` và `UpdatedAt` có thể trống khi chưa nhập. |
| `ApprovalRecord` | PK `ApprovalRecordId`; FK `GradeSheetId → GradeSheet`, `DecidedBy → UserAccount` | `Decision`, `Reason`, `DecidedAt`. Lịch sử nhiều lần gửi và xét duyệt có thể có nhiều dòng. |
| `GradeChangeHistory` | PK `HistoryId`; FK `GradeEntryId → GradeEntry`, `ChangedBy → UserAccount` | `OldScore`, `NewScore`, `Reason`, `ChangedAt`. |

### 2.4 Phân quyền, nhật ký và thông báo

| Bảng | Khóa và quan hệ | Các trường nghiệp vụ còn lại |
|---|---|---|
| `Role` | PK `RoleId` | `RoleName`, `Description`. |
| `Permission` | PK `PermissionId` | `PermissionCode`, `PermissionName`. |
| `RolePermission` | PK ghép `RoleId + PermissionId`; hai FK tương ứng | Ánh xạ vai trò với quyền. |
| `UserRoleAssignment` | PK `AssignmentId`; FK `UserId → UserAccount`, `RoleId → Role` | `AssignedAt`, `Status`. |
| `UserScopeAssignment` | PK `ScopeAssignmentId`; FK `UserId → UserAccount` | `ScopeType`, `ScopeReferenceId`, `ValidFrom`, `ValidTo`. Khi loại phạm vi là khoa, mã tham chiếu biểu diễn khoa được giao. |
| `AuditLog` | PK `AuditLogId`; FK tùy chọn `UserId → UserAccount` | `Action`, `EntityType`, `EntityId`, `Details`, `CreatedAt`. |
| `Notification` | PK `NotificationId`; FK `UserId → UserAccount` | `Title`, `Message`, `CreatedAt`, `IsRead`. Có bảng trong mô hình. Mức độ phát sinh dữ liệu từ từng thao tác cần kiểm tra riêng. |

## 3. Luồng xử lý và điểm đối chiếu

| Luồng | Dữ liệu và cách xử lý | Cần đối chiếu |
|---|---|---|
| Danh sách lớp hành chính | `AdministrativeClass → Major → Faculty`, đếm hồ sơ theo `Student.ClassId`. Nút **Xem sinh viên** mở danh sách với bộ lọc lớp tương ứng. | Mở các lớp thấy trong giao diện như BA26A, CS26A, SE26A và SE26B. So sánh tên ngành, tên khoa và số hồ sơ với truy vấn C03. Lớp chưa có hồ sơ hiển thị 0. |
| Lớp học phần và lịch | Lớp học phần xác định môn, kỳ và giảng viên. Lịch là tập buổi gắn với `SectionId`. Quản lý lịch xét giao nhau theo lớp, phòng hoặc giảng viên. | Kiểm tra phòng, khoảng giờ và các cặp lịch cùng kỳ. Lịch kết thúc đúng lúc lịch tiếp theo bắt đầu không được tính là giao nhau trong phép kiểm tra. |
| Đợt đăng ký học phần | Đợt gắn học kỳ, có khoảng thời gian và trạng thái `Planned → Open → Closed`. | So sánh kỳ của đợt với kỳ của lớp. Kiểm tra đợt có giờ bắt đầu trước giờ kết thúc và không có nhiều đợt `Open` cho cùng kỳ. |
| Sinh viên tự đăng ký và hủy | Từ tài khoản liên kết hồ sơ sinh viên, hệ thống xác định lớp học phần, kiểm tra trạng thái lớp, đợt đăng ký, số chỗ, đăng ký trùng và giao giờ trong luồng self-service. Hủy cập nhật hàng ghi danh sang `Cancelled`. | Đối chiếu `StudentId + SectionId`, trạng thái `Registered`, `Completed`, `Cancelled`, sức chứa và thời khóa biểu sau thao tác. Nhóm D là ảnh chụp dữ liệu, không xác nhận kiểm tra đồng thời hoặc kết quả thao tác. |
| Thời khóa biểu và lịch giảng dạy | Thời khóa biểu sinh viên dựa trên ghi danh và các buổi của lớp học phần. Lịch giảng dạy dựa trên lớp được phân công cho giảng viên và buổi tương ứng. | Cùng `SectionId` phải tham chiếu cùng các buổi học. Lớp hành chính là cơ cấu hồ sơ và không tự tạo ghi danh, lịch hay điểm. |
| Nhập và gửi điểm | Điểm thành phần gắn bảng điểm, ghi danh và thành phần của môn. Trạng thái cho phép sửa là `Draft` hoặc `Returned`. Khi gửi, hệ thống kiểm tra thành phần bắt buộc và tổng trọng số. | Thành phần thuộc đúng môn, sinh viên thuộc đúng lớp học phần, trọng số hợp lệ và các điểm đã nhập nằm trong thang 0–10. |
| Xét duyệt và công bố | `Draft/Returned → Submitted → Approved hoặc Returned`. Sau khi duyệt, `Approved → Published`. Quyết định được lưu riêng, có lý do nếu trả lại. | So bảng điểm với quyết định mới nhất và thời điểm gửi, duyệt, công bố. Lịch sử xét duyệt của Approver cần đúng phạm vi khoa. Kiểm tra tài khoản sinh viên chỉ xem điểm đã công bố của chính mình. |
| Tài khoản, vai trò và phạm vi | Quyền đi theo tài khoản, gán vai trò, ánh xạ quyền và phạm vi nghiệp vụ. Năm vai trò theo thiết kế là Administrator, Lecturer, Student, Academic Approver và Academic Staff. | So các bảng `UserRoleAssignment`, `RolePermission`, `UserScopeAssignment` với quyền trên giao diện. Trạng thái kiểm thử thực tế của Academic Approver và Academic Staff cần được xác nhận riêng. |

## 4. Nguồn đối chiếu trong dự án

| Nguồn | Dùng để kiểm tra |
|---|---|
| `src/SIMS.Infrastructure/Persistence/Configurations/SIMSDbContext.cs` và các tệp `*Configuration.cs` | Danh sách bảng EF, ánh xạ, khóa, chỉ mục và ràng buộc theo mã nguồn. |
| `src/SIMS.Domain/` | Thuộc tính của các thực thể và kiểu C#. |
| `src/SIMS.Application/Services/` | Kiểm tra nghiệp vụ đăng ký, trạng thái bảng điểm và công bố. |
| `src/SIMS.Web/Controllers/` | Điểm vào của các thao tác quản trị, đăng ký tự phục vụ và xem lịch. |
| `src/SIMS.Infrastructure/Repositories/AdministrativeClassRepository.cs` | Truy vấn lấy tên ngành, tên khoa và đếm hồ sơ theo lớp hành chính. |
