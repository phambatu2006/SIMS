# Báo cáo Giai đoạn 1 — 10/11/2026

## Thực hiện
- Tạo SIMS.sln, 4 project src và SIMS.Tests bằng template .NET CLI.
- Template được sinh bởi SDK 9.0.318, sau đó target được đặt thành net10.0 theo tài liệu.
- Thiết lập references đúng Package Diagram; tests tham chiếu ba project cần kiểm tra.
- Có nullable, implicit usings, deterministic build và global.json chọn SDK 10.
- Cấu hình DI, MVC, health endpoint, HTTPS, HSTS và error handler.
- Chỉ tạo thư mục dự phòng module; chưa thêm entity/service/repository nghiệp vụ.
- Không chạy Python, SQL hoặc migration; không thay đổi UML.

## Vị trí
Đường dẫn dự kiến C:\xampp-repair\htdocs\hotel-booking không tồn tại.
Thử tạo thư mục bị Access denied. Source được tạo trong thư mục làm việc của chat.
Có thể di chuyển toàn bộ thư mục SIMS sang vị trí mong muốn mà không sửa source.

## Kết quả thực tế
- dotnet build SIMS.sln --configuration Release: exit -2147450735.
- dotnet test SIMS.sln --configuration Release: exit -2147450735.
- Nguyên nhân chung: global.json yêu cầu SDK 10.0.100 hoặc SDK stable 10.0
  phù hợp rollForward; máy chỉ có SDK 9.0.203 và 9.0.318.
- Chưa biên dịch source, chưa restore NuGet, chưa chạy test, chưa chạy web.
- Thử tải dotnet-install.ps1 vào workspace bị mạng chặn (socket access forbidden).
  Không cài được SDK, không thay đổi .NET đã cài của máy.
- Không có kết luận về lỗi compile/runtime cho đến khi chạy bằng SDK đúng.

## Quyết định phạm vi
Chưa chọn Identity mapping, kiểu ID, quan hệ GradeSheet–Enrollment hoặc chiến lược
migration vì đó là các điểm thiết kế chưa chốt và không cần cho Project Setup.
Không đăng ký fake repository hoặc giả vờ database đã sẵn sàng.

## Danh mục file
Xem FILES.txt: danh sách toàn bộ file source và tài liệu bàn giao, gồm file template
MVC và thư viện frontend đi kèm. Không bao gồm SDK cache hoặc thư mục làm việc ngoài SIMS.

## Trạng thái nghiệm thu
Source scaffold đã tạo. Build, test và chạy web vẫn là các tiêu chí chưa đạt bằng chứng.
Hướng dẫn chạy lại và tiêu chí hoàn thành nằm trong README.md.
