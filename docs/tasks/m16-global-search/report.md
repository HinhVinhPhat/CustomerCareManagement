# M16 - Báo cáo

## 1. Đã làm

- **CSDL**: thêm `database/09_GlobalSearch.sql` với `sp_GlobalSearch @Keyword, @Role, @Take`. Một
  resultset gồm bốn nhóm `Customer`, `Contract`, `Feedback`, `Care`; lọc quyền trong thủ tục (Support
  không nhận `Contract`); `TotalRows` là tổng số khớp trước khi cắt `@Take`; từ khoá dưới 2 ký tự trả
  resultset rỗng. `GRANT EXECUTE` cho `role_Sales`, `role_Support`.
- **Ứng dụng**:
  - `Helpers/WorkConstants.cs`: `Search.PerSectionRows`, `Search.Sections`, `CareStatus.FilterAll`.
  - `Models/ViewModels/SearchViewModels.cs`: ViewModel trang kết quả + `SearchEmptyModel`.
  - `Services/ISearchService.cs`, `Services/SearchService.cs`: gọi thủ tục một lần, dựng nhóm, dòng,
    URL "xem tất cả" và badge; dịch lỗi SQL sang resource key.
  - `Controllers/SearchController.cs`: `GET /search?q=`, `[Authorize]`.
  - `Views/Search/Index.cshtml` + `_SearchSection.cshtml`, `_SearchRow.cshtml`, `_SearchEmpty.cshtml`.
  - `Views/Shared/_Topbar.cshtml`: action `/search`, giữ `q`, thêm `data-all-label/data-all-url`.
  - `wwwroot/js/site.js`: mục "Xem tất cả kết quả" dưới dropdown gợi ý.
  - `wwwroot/css/site.css`: `.suggest-all`.
- **Lọc danh sách khớp kết quả tìm kiếm**:
  - `ContractService`: `q` khớp tên khách hoặc ghi chú.
  - `FeedbackService`: `q` khớp tên khách hoặc nội dung, cả danh sách mở và đã đóng.
  - `CareService` + `CareFilter`: `q` khớp tên khách hoặc nội dung; thêm `status` với `All` để link
    tìm kiếm mở cả việc `Planned`/`Cancelled`.
  - `CareController` + `_LogFilterBar.cshtml`: ô chọn trạng thái (Done mặc định).
- **Resource VI/EN**: 18 key mới (`Search_*`) và cập nhật placeholder ba ô tìm + ô topbar.
- **Tài liệu**: `database/init.sh`, `README.md`, `schema.md`, `TestDatabase.cs` thêm file 09; cập nhật
  `docs/design.md`; thêm `requirements.md`, `plan.md`, `test-results.md`, `bug-report.md`, báo cáo này.

## 2. Kiểm chứng đã chạy

- `dotnet build`: 0 lỗi (1 cảnh báo có sẵn).
- `dotnet test`: **233/233 PASS**, gồm 11 test mới của M16 trên SQL Server thật.
- Kiểm tra tay qua ứng dụng ở `http://localhost:5199`: 4 nhóm cho Manager, 3 nhóm cho Support, Sales có
  hợp đồng, link "Xem tất cả" đúng đích, từ khoá ngắn/không có/không kết quả, EN và VI. Chi tiết ở
  `test-results.md`.

## 3. Chưa chạy

- Chưa bấm thử bằng trình duyệt thật (dropdown và phím Enter mới kiểm qua HTML máy chủ trả về).
- Chưa chạy lại trên Docker.

## 4. Bước tiếp theo

Chờ bạn duyệt kết quả M16 để commit (SQL, tài liệu, ứng dụng, test) và push.
