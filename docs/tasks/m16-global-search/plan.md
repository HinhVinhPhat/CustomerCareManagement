# M16 - Kế hoạch triển khai

Thứ tự: SQL → entity/service → controller → view → resource → test. Mỗi bước build được.

## Bước 1 - SQL `database/09_GlobalSearch.sql`

1. `CREATE OR ALTER PROCEDURE dbo.sp_GlobalSearch` với
   `@Keyword NVARCHAR(100)`, `@Role NVARCHAR(20)`, `@EmployeeID INT = NULL`, `@Take INT = 5`.
2. Trả về **một** resultset: `Section`, `RefID`, `Title`, `Subtitle`, `Code` (giá trị coded),
   `CodeGroup` (nhóm nhãn: `CustomerType`/`Contract_Status`/`Priority`/`Care_Status`), `EventDate`,
   `TotalRows`.
3. Bốn nhánh `UNION ALL` đều gom trong CTE `Matched`, rồi `COUNT(*) OVER (PARTITION BY Section)` cho
   `TotalRows` và `ROW_NUMBER()` để cắt `@Take` dòng mỗi nhóm.
4. Khớp từ khoá (`LIKE '%' + @Keyword + '%'`):
   - Khách hàng: `CustomerName`, `Email`, `Phone`.
   - Hợp đồng: `CustomerName`, `Note`, `CAST(ContractID AS NVARCHAR(20))`.
   - Phản hồi: `Content`, `CustomerName`, `ServiceRequestTitle`.
   - Việc chăm sóc: `Content`, `CustomerName`, `Phone`.
5. Lọc vai trò ngay trong CTE: `Contract` chỉ khi `@Role IN (N'Manager', N'Sales')`; ba nhóm còn lại
   khi `@Role IN (N'Manager', N'Sales', N'Support')`.
6. Chặn từ khoá rỗng/ngắn: `IF @Keyword IS NULL OR LEN(LTRIM(RTRIM(@Keyword))) < 2 RETURN;`
   (vẫn trả resultset rỗng đúng cột để EF không lỗi).
7. `GRANT EXECUTE` cho `app_ccm` theo mẫu các file 06-08.
8. Thêm file vào `database/init.sh` (sau 08), `README.md`, `schema.md`, `tests/CcmWeb.Tests/TestDatabase.cs`.

## Bước 2 - Entity + Service

1. `Models/Entities/GlobalSearchRow.cs`: class thuộc tính settable (giống `CustomerSearchRow`).
2. `Services/ISearchService.cs` + `SearchService.cs`:
   - `Task<GlobalSearchViewModel> SearchAsync(string? keyword, string? role, int? employeeId, CancellationToken)`.
   - Cắt khoảng trắng, kiểm `MinKeywordLength`, gọi `db.Database.SqlQueryRaw<GlobalSearchRow>` với tham
     số, gom nhóm theo `Section`, dịch `Code`/`CodeGroup` bằng `localizer` ở ViewModel? Không: giữ
     `Code`/`CodeGroup` trong row, view dùng `L.Label(...)` như các trang khác.
   - `BusinessException` khi SQL lỗi, log `SqlException`/`DbUpdateException`.
3. Đăng ký DI trong `Program.cs`.

## Bước 3 - Controller + ViewModel

1. `Models/ViewModels/SearchViewModels.cs`: `GlobalSearchViewModel` (Keyword, TooShort, ErrorKey,
   `IReadOnlyList<GlobalSearchGroup>`), `GlobalSearchGroup` (Section, TitleKey, Total, Rows, MoreUrl()),
   `GlobalSearchResult` (RefId, Title, Subtitle, Code, CodeGroup, EventDate, Url, BadgeClass).
   URL và badge tính trong ViewModel/service bằng `WorkConstants`, không trong view.
2. `Controllers/SearchController.cs`: `[Authorize]`, `[HttpGet("/search")]`, nhận `q`, gọi service,
   trả `Views/Search/Index.cshtml`.

## Bước 4 - View + JS

1. `Views/Search/Index.cshtml`: header + từ khoá + `<partial>` cho từng nhóm / rỗng / lỗi.
2. `Views/Search/_SearchSection.cshtml`, `_SearchRow.cshtml`, `_SearchEmpty.cshtml`.
3. `Views/Shared/_Topbar.cshtml`: `action="/search"`, giữ `name="q"`, thêm `value="@Context.Request.Query["q"]"`
   khi đang ở `/search`; dropdown vẫn là gợi ý khách hàng.
4. `wwwroot/js/site.js`: sau danh sách gợi ý, thêm mục "Xem tất cả kết quả" trỏ `/search?q=...`
   (dùng `data-all-label` trên input để lấy nhãn từ resource).

## Bước 5 - Resource VI/EN

Thêm key (cả hai file, cùng thứ tự):
`Search_Title`, `Search_Subtitle`, `Search_TooShort`, `Search_Empty` (có `{0}`), `Search_Group_Customer`,
`Search_Group_Contract`, `Search_Group_Feedback`, `Search_Group_Care`, `Search_ViewAll`, `Search_SeeAll`,
`Search_Keyword`, `Search_NoKeyword`, `Search_Error`, `Search_Open`, `Search_BackToDashboard`.

## Bước 6 - Test

1. `tests/CcmWeb.Tests/SearchDatabaseTests.cs`: gọi thẳng `sp_GlobalSearch` trên `CustomerCareDB_Test`:
   - từ khoá khớp khách + hợp đồng + phản hồi + việc;
   - Support không nhận `Section = 'Contract'`, Sales có;
   - `@Take` cắt đúng 5 dòng, `TotalRows` = tổng thật;
   - từ khoá 1 ký tự trả 0 dòng.
2. `tests/CcmWeb.Tests/SearchRulesTests.cs`: service/controller không cần DB - kiểm `MinKeywordLength`,
   dựng URL "xem tất cả", ánh xạ `Section` → resource key, badge.
3. Chạy tay trên ứng dụng: topbar → Enter, Support/Sales, "Xem tất cả", từ khoá ngắn, không kết quả.
4. Ghi `test-results.md`, lỗi vào `bug-report.md`, báo cáo `report.md`.
