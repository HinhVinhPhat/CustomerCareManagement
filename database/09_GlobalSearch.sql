/* =====================================================================
   File 9/9: Global search (M16)
     One procedure behind the topbar search box: a single call returns the
     best rows of every section the signed-in role may see - customers,
     contracts, feedback and care tasks - together with the total number of
     matches in that section.

   Requires files 01-03 (CUSTOMER, CONTRACT, FEEDBACK, CARE) and file 07
   (vw_ContractInfo, vw_CareSchedule). Safe to run again: the procedure is
   re-created.
   ===================================================================== */
SET NOCOUNT ON;
GO

/* ====================== 1. PROCEDURE ====================== */

-- @Role decides which sections are searched - the role check is not left to the screen.
--   Manager, Sales : customers + contracts + feedback + care
--   Support        : customers + feedback + care   (contracts are Manager/Sales only)
-- @Take caps the rows returned per section; the page draws its own "see all" link from TotalRows.
-- The procedure returns natural values only (a name, a phone, a coded value); the page composes the
-- sentences from resource keys, so nothing shown on screen is hard-coded here.
CREATE OR ALTER PROCEDURE dbo.sp_GlobalSearch
    @Keyword NVARCHAR(100),
    @Role    NVARCHAR(20),
    @Take    INT = 5
AS
BEGIN
    SET NOCOUNT ON;

    SET @Keyword = NULLIF(LTRIM(RTRIM(@Keyword)), N'');
    IF @Take IS NULL OR @Take < 1 SET @Take = 5;
    IF @Take > 20 SET @Take = 20;

    -- A keyword shorter than the minimum never reaches the database from the screen; a hand-written
    -- call gets the same empty shape back instead of an error.
    IF @Keyword IS NULL OR LEN(@Keyword) < 2
    BEGIN
        SELECT CAST(NULL AS NVARCHAR(20)) AS Section, CAST(NULL AS INT) AS RefID,
               CAST(NULL AS NVARCHAR(200)) AS Title, CAST(NULL AS NVARCHAR(200)) AS Line1,
               CAST(NULL AS NVARCHAR(200)) AS Line2, CAST(NULL AS NVARCHAR(30)) AS Code,
               CAST(NULL AS NVARCHAR(30)) AS CodeGroup, CAST(NULL AS DATE) AS EventDate,
               CAST(NULL AS INT) AS TotalRows
        WHERE 1 = 0;
        RETURN;
    END;

    DECLARE @IsStaff BIT =
        CASE WHEN @Role IN (N'Manager', N'Sales', N'Support') THEN 1 ELSE 0 END;
    DECLARE @SeesContracts BIT =
        CASE WHEN @Role IN (N'Manager', N'Sales') THEN 1 ELSE 0 END;

    ;WITH Matched AS (
        -- Customers: name, email, phone. A deactivated customer still matches, because looking a
        -- customer up is exactly when the owner wants to find one that was put aside.
        SELECT N'Customer' AS Section, k.CustomerID AS RefID,
               k.CustomerName AS Title, k.Phone AS Line1, k.Email AS Line2,
               k.CustomerType AS Code, N'CustomerType' AS CodeGroup,
               CAST(k.CreatedDate AS DATE) AS EventDate,
               CAST(k.CreatedDate AS DATETIME) AS SortDate
        FROM dbo.CUSTOMER k
        WHERE @IsStaff = 1
          AND (k.CustomerName LIKE N'%' + @Keyword + N'%'
            OR k.Email LIKE N'%' + @Keyword + N'%'
            OR k.Phone LIKE N'%' + @Keyword + N'%')

        UNION ALL

        -- Contracts: customer name, note, or the contract number typed as a keyword.
        SELECT N'Contract', c.ContractID,
               c.CustomerName, c.FullName, CONVERT(NVARCHAR(10), c.EndDate, 103),
               c.Status, N'Contract_Status',
               c.EndDate,
               CAST(c.SignDate AS DATETIME)
        FROM dbo.vw_ContractInfo c
        WHERE @SeesContracts = 1
          AND (c.CustomerName LIKE N'%' + @Keyword + N'%'
            OR c.Note LIKE N'%' + @Keyword + N'%'
            OR CONVERT(NVARCHAR(20), c.ContractID) = @Keyword)

        UNION ALL

        -- Feedback: the text, the customer, and the service request it came from. The open-feedback
        -- view only holds unresolved rows; a search must also find one that was already handled, so
        -- this reads the table itself and shows the real status.
        SELECT N'Feedback', p.FeedbackID,
               p.Content, k.CustomerName, n.FullName,
               p.FeedbackStatus, N'FeedbackStatus',
               p.DueDate,
               p.CreatedTime
        FROM dbo.FEEDBACK p
        JOIN dbo.CUSTOMER k ON k.CustomerID = p.CustomerID
        LEFT JOIN dbo.EMPLOYEE n ON n.EmployeeID = p.EmployeeID
        LEFT JOIN dbo.SERVICE_REQUEST r ON r.RequestID = p.ServiceRequestID
        WHERE @IsStaff = 1
          AND (p.Content LIKE N'%' + @Keyword + N'%'
            OR k.CustomerName LIKE N'%' + @Keyword + N'%'
            OR r.Title LIKE N'%' + @Keyword + N'%')

        UNION ALL

        -- Care tasks: the task text, the customer, their phone. Every task, not only the planned
        -- ones the schedule view keeps.
        SELECT N'Care', c.CareID,
               c.Content, k.CustomerName, n.FullName,
               c.Status, N'Care_Status',
               c.ScheduledDate,
               CAST(COALESCE(c.ScheduledDate, c.CareDate) AS DATETIME)
        FROM dbo.CARE c
        JOIN dbo.CUSTOMER k ON k.CustomerID = c.CustomerID
        LEFT JOIN dbo.EMPLOYEE n ON n.EmployeeID = c.AssignedEmployeeID
        WHERE @IsStaff = 1
          AND (c.Content LIKE N'%' + @Keyword + N'%'
            OR k.CustomerName LIKE N'%' + @Keyword + N'%'
            OR k.Phone LIKE N'%' + @Keyword + N'%')
    ),
    Ranked AS (
        SELECT m.*,
               COUNT(*) OVER (PARTITION BY m.Section) AS TotalRows,
               ROW_NUMBER() OVER (PARTITION BY m.Section ORDER BY m.SortDate DESC, m.RefID DESC) AS RowNo
        FROM Matched m
    )
    SELECT Section, RefID, Title, Line1, Line2, Code, CodeGroup, EventDate, TotalRows
    FROM Ranked
    WHERE RowNo <= @Take
    -- The page draws the sections in this order; the same order is used here so the rows arrive
    -- sorted and the view does not have to sort them again.
    ORDER BY CASE Section
                 WHEN N'Customer' THEN 1
                 WHEN N'Contract' THEN 2
                 WHEN N'Feedback' THEN 3
                 ELSE 4
             END,
             RowNo;
END;
GO

/* ====================== 2. PERMISSIONS ====================== */
-- The web application connects as app_ccm, a member of role_Manager, which already has EXECUTE on
-- the schema. The role split that matters is @Role inside the procedure, so a Sales or Support
-- user never receives a contract row even though the login could read the table.

GRANT EXECUTE ON dbo.sp_GlobalSearch TO role_Sales, role_Support;
GO

/* ====================== 3. SMOKE TEST (optional - uncomment and run by hand) ======================
EXEC dbo.sp_GlobalSearch @Keyword = N'ABC', @Role = N'Manager';
EXEC dbo.sp_GlobalSearch @Keyword = N'ABC', @Role = N'Support';   -- no Contract rows
EXEC dbo.sp_GlobalSearch @Keyword = N'A',   @Role = N'Manager';   -- 0 rows
*/
