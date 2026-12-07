# SIMS — Giai đoạn 1: Project Setup

## Phạm vi và trạng thái

Source nền tảng C# / ASP.NET Core MVC, target net10.0 theo lộ trình thiết kế.
Chưa triển khai entity nghiệp vụ, EF Core, kết nối SQL Server, xác thực, sinh viên,
đăng ký học hoặc điểm. Không có SQL/migration nào được chạy.

Đã gọi build và test ngày 10/11/2026. Cả hai bị chặn vì máy chỉ có SDK
9.0.203/9.0.318, thiếu SDK 10. Không có test nào được thực thi.
Xem docs/build.log, docs/test.log và docs/PHASE_1_REPORT.md.
Không coi bộ khung đã được xác nhận chạy cho đến khi kiểm tra lại với SDK 10.

## Mở bằng Visual Studio

1. Chép/giải nén toàn bộ thư mục SIMS vào thư mục làm việc có quyền ghi.
2. Cài .NET 10 SDK (10.0.100 hoặc feature band 10.0 cao hơn, bản stable).
   global.json chỉ cho phép SDK 10.0; không tự đổi target sang .NET 9.
3. Dùng Visual Studio có hỗ trợ target .NET 10 và workload
   "ASP.NET and web development". Kiểm tra SDK qua terminal: dotnet --info.
4. Mở SIMS.sln. Chờ NuGet restore; cần truy cập nguồn NuGet.
5. Chuột phải SIMS.Web → Set as Startup Project.
6. Build → Build Solution.
7. Chọn profile https rồi F5/Ctrl+F5. Profile mặc định dùng
   https://localhost:7153 và http://localhost:5243.
8. Nếu cần tin cậy chứng chỉ HTTPS local, chạy dotnet dev-certs https --trust.
9. Test → Test Explorer → Run All Tests.

Không cần SQL Server để chạy bộ khung giai đoạn 1. Không đặt mật khẩu hoặc
connection string thật trong appsettings.json; giai đoạn này chưa đọc connection string.

## Lệnh chạy từ thư mục chứa SIMS.sln

    dotnet --info
    dotnet restore SIMS.sln
    dotnet build SIMS.sln --configuration Release --no-restore
    dotnet test SIMS.sln --configuration Release --no-build --logger "trx;LogFileName=phase1.trx" --results-directory TestResults
    dotnet run --project src/SIMS.Web/SIMS.Web.csproj --launch-profile https

Sau khi ứng dụng chạy, truy cập trang chủ và /health.
Endpoint /health chỉ phản ánh nền tảng health-check, KHÔNG kiểm tra SQL Server,
xác thực hoặc mức độ sẵn sàng của các module.

## Cấu trúc

- src/SIMS.Web: Controllers, Views, ViewModels, Extensions, wwwroot, Properties.
- src/SIMS.Application: Authorization, Enrollment, Grading, Reporting, Contracts, Queries.
- src/SIMS.Domain: IdentityAcademic, CourseEnrollment, Grading, Shared.
- src/SIMS.Infrastructure: Persistence/Configurations, Repositories, Security, Notifications.
- tests/SIMS.Tests: kiểm tra DI/health service và hướng project reference.
- docs: báo cáo, log và danh mục source.

Các thư mục module chỉ có .gitkeep, chưa có implementation.

## Kiến trúc và DI

Web → Application + Infrastructure (composition root).
Application → Domain. Infrastructure → Application + Domain.
Domain không có project reference.

Program.cs đăng ký MVC, AddApplication(), AddInfrastructure(); ánh xạ route MVC,
static assets và /health. AddApplication là điểm đăng ký cho giai đoạn sau,
hiện chưa có service nghiệp vụ. AddInfrastructure hiện đăng ký health checks.

Application và Infrastructure dùng FrameworkReference Microsoft.AspNetCore.App
để dùng DI từ shared framework, chưa có NuGet runtime package.
Domain không tham chiếu shared framework.

## Dependency được khai báo

- Web: Microsoft.NET.Sdk.Web / Microsoft.AspNetCore.App implicit.
- Application, Infrastructure: Microsoft.AspNetCore.App FrameworkReference.
- Tests: Microsoft.NET.Test.Sdk 17.12.0, xunit 2.9.2,
  xunit.runner.visualstudio 2.8.2, coverlet.collector 6.0.2.
- Frontend: Bootstrap, jQuery, jQuery Validation và jQuery Validation Unobtrusive
  được template MVC đóng gói trong wwwroot/lib; giữ nguyên license đi kèm.
  Layout hiện chỉ tải CSS Bootstrap.
- Chưa thêm EF Core SQL Server, Identity hoặc thư viện nghiệp vụ.
- Các PackageReference test chưa được restore thành công trên môi trường hiện tại.

## Kiểm thử đã viết, chưa chạy

- CompositionRoot_ResolvesHealthService: dựng DI với validation, resolve health service.
- ProjectReferences_FollowPackageDiagram: 4 trường hợp kiểm tra chính xác project reference
  của Domain, Application, Infrastructure và Web.

Tổng cộng dự kiến 5 test cases. Không có test nghiệp vụ giả lập hoặc Assert.True(true).

## Tiêu chí đóng giai đoạn 1

- Đủ năm project và tham chiếu đúng thiết kế: đã tạo, kiểm tra tĩnh.
- Cấu trúc thư mục, composition root, cấu hình Development/HTTPS/error handling: đã tạo.
- Không viết trước module nghiệp vụ: đáp ứng.
- Source, tài liệu và danh mục file: đã bàn giao.
- Restore/build Release thành công trên SDK 10: CHƯA XÁC NHẬN.
- 5 test cases pass: CHƯA XÁC NHẬN.
- Trang MVC và /health chạy qua HTTPS: CHƯA XÁC NHẬN.

Phần source setup đã chuẩn bị; giai đoạn 1 chưa đủ điều kiện nghiệm thu chạy thực tế.
