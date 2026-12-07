/* =====================================================================
   File 10/10: SLA BY WORKING HOURS (M18)
   RUN ORDER: 01 -> 02 -> 03 -> 04 -> 05 -> 06 -> 07 -> 08 -> 09 -> 10

   Until now the feedback SLA added plain clock hours to CreatedTime, so a
   ticket opened at 16:00 on Friday with a 24-hour target was treated as
   overdue on Saturday afternoon - outside the hours anyone works. This file
   makes the clock count working hours only:
     - WORKING_HOUR : the weekly timetable (Monday-Friday 08:00-17:00 by default)
     - HOLIDAY      : days that are working days by weekday but not actually worked
     - fn_AddWorkingHours : add N working hours to a moment, skipping nights,
       weekends and holidays
   The feedback trigger and vw_FeedbackSla then use that function.

   Requires file 07 (SLA_POLICY, FEEDBACK, vw_FeedbackSla). Safe to run again:
   the tables are only created when missing, missing weekdays/holidays are
   inserted, and the function / trigger / view are re-created every time.
   File 10 must run after 07: running 07 again puts the old clock-hour trigger
   back, so run 10 again afterwards.

   Only feedback inserted from now on gets a working-hour due date. Existing
   FEEDBACK.DueDate values are left untouched: an explicit due date typed by an
   employee cannot be told apart from one the old trigger filled in.
   ===================================================================== */
USE CustomerCareDB;
GO
SET NOCOUNT ON;
GO

/* ====================== 1. WORKING TIMETABLE ====================== */

IF OBJECT_ID(N'dbo.WORKING_HOUR', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WORKING_HOUR (
        DayOfWeek TINYINT NOT NULL PRIMARY KEY,   -- 1 = Monday ... 7 = Sunday, independent of DATEFIRST
        IsWorking BIT     NOT NULL,
        StartTime TIME(0) NULL,
        EndTime   TIME(0) NULL,
        CONSTRAINT CHK_WorkingHour_Day
            CHECK (DayOfWeek BETWEEN 1 AND 7),
        CONSTRAINT CHK_WorkingHour_Time
            CHECK ((IsWorking = 0 AND StartTime IS NULL AND EndTime IS NULL)
                OR (IsWorking = 1 AND StartTime IS NOT NULL AND EndTime IS NOT NULL
                    AND StartTime < EndTime))
    );
END;
GO

-- Monday-Friday 08:00-17:00; Saturday and Sunday are days off. Only missing days are added, so an
-- edited timetable survives another run of this file.
INSERT INTO dbo.WORKING_HOUR (DayOfWeek, IsWorking, StartTime, EndTime)
SELECT v.DayOfWeek, v.IsWorking, v.StartTime, v.EndTime
FROM (VALUES
    (1, 1, CAST('08:00' AS TIME(0)), CAST('17:00' AS TIME(0))),
    (2, 1, CAST('08:00' AS TIME(0)), CAST('17:00' AS TIME(0))),
    (3, 1, CAST('08:00' AS TIME(0)), CAST('17:00' AS TIME(0))),
    (4, 1, CAST('08:00' AS TIME(0)), CAST('17:00' AS TIME(0))),
    (5, 1, CAST('08:00' AS TIME(0)), CAST('17:00' AS TIME(0))),
    (6, 0, NULL, NULL),
    (7, 0, NULL, NULL)
) AS v (DayOfWeek, IsWorking, StartTime, EndTime)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WORKING_HOUR w WHERE w.DayOfWeek = v.DayOfWeek);
GO

/* ====================== 2. HOLIDAYS ====================== */

IF OBJECT_ID(N'dbo.HOLIDAY', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HOLIDAY (
        HolidayDate DATE          NOT NULL PRIMARY KEY,
        HolidayName NVARCHAR(100) NOT NULL
    );
END;
GO

-- Vietnamese public holidays. Tet follows the lunar calendar, so the dates are listed per year;
-- add next year's dates here when they are announced.
INSERT INTO dbo.HOLIDAY (HolidayDate, HolidayName)
SELECT v.HolidayDate, v.HolidayName
FROM (VALUES
    (CAST('2026-01-01' AS DATE), N'Tết Dương lịch'),
    (CAST('2026-02-16' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2026-02-17' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2026-02-18' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2026-02-19' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2026-02-20' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2026-04-30' AS DATE), N'Ngày Giải phóng miền Nam'),
    (CAST('2026-05-01' AS DATE), N'Ngày Quốc tế Lao động'),
    (CAST('2026-09-02' AS DATE), N'Quốc khánh'),
    (CAST('2027-01-01' AS DATE), N'Tết Dương lịch'),
    (CAST('2027-02-06' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2027-02-07' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2027-02-08' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2027-02-09' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2027-02-10' AS DATE), N'Tết Nguyên Đán'),
    (CAST('2027-04-30' AS DATE), N'Ngày Giải phóng miền Nam'),
    (CAST('2027-05-01' AS DATE), N'Ngày Quốc tế Lao động'),
    (CAST('2027-09-02' AS DATE), N'Quốc khánh')
) AS v (HolidayDate, HolidayName)
WHERE NOT EXISTS (SELECT 1 FROM dbo.HOLIDAY h WHERE h.HolidayDate = v.HolidayDate);
GO

/* ====================== 3. ADD WORKING HOURS ====================== */

-- Adds @Hours working hours to @Start. Nights, weekends and holidays do not count.
--   Monday 16:00 + 4h  -> Tuesday 11:00
--   Friday 16:00 + 4h  -> Monday 11:00
-- The weekday is derived from a fixed Monday (1900-01-01) so the result never depends on DATEFIRST.
CREATE OR ALTER FUNCTION dbo.fn_AddWorkingHours
(
    @Start DATETIME2(0),
    @Hours INT
)
RETURNS DATETIME2(0)
AS
BEGIN
    IF @Start IS NULL RETURN NULL;
    IF @Hours IS NULL OR @Hours <= 0 RETURN @Start;

    DECLARE @current DATETIME2(0) = @Start;
    DECLARE @remainingMinutes INT = @Hours * 60;
    DECLARE @guard INT = 0;

    WHILE @remainingMinutes > 0 AND @guard < 10000
    BEGIN
        SET @guard += 1;

        DECLARE @day DATE = CAST(@current AS DATE);
        DECLARE @dayStart DATETIME2(0) = CAST(@day AS DATETIME2(0));
        DECLARE @weekday INT =
            ((DATEDIFF(DAY, CONVERT(DATE, '19000101', 112), @day) % 7) + 7) % 7 + 1;

        DECLARE @isWorking BIT = 0;
        DECLARE @openTime TIME(0);
        DECLARE @closeTime TIME(0);

        SELECT @isWorking = w.IsWorking, @openTime = w.StartTime, @closeTime = w.EndTime
        FROM dbo.WORKING_HOUR w
        WHERE w.DayOfWeek = @weekday;

        -- A missing weekday row is treated as a day off, so a half-filled timetable is harmless.
        IF ISNULL(@isWorking, 0) = 0
           OR EXISTS (SELECT 1 FROM dbo.HOLIDAY h WHERE h.HolidayDate = @day)
        BEGIN
            SET @current = DATEADD(DAY, 1, @dayStart);
            CONTINUE;
        END;

        DECLARE @openAt DATETIME2(0) = DATEADD(
            MINUTE, DATEDIFF(MINUTE, CAST('00:00' AS TIME(0)), @openTime), @dayStart);
        DECLARE @closeAt DATETIME2(0) = DATEADD(
            MINUTE, DATEDIFF(MINUTE, CAST('00:00' AS TIME(0)), @closeTime), @dayStart);

        -- Before opening: wait for the door to open. After closing: start again tomorrow.
        IF @current < @openAt SET @current = @openAt;
        IF @current >= @closeAt
        BEGIN
            SET @current = DATEADD(DAY, 1, @dayStart);
            CONTINUE;
        END;

        DECLARE @availableMinutes INT = DATEDIFF(MINUTE, @current, @closeAt);

        IF @remainingMinutes <= @availableMinutes
        BEGIN
            SET @current = DATEADD(MINUTE, @remainingMinutes, @current);
            SET @remainingMinutes = 0;
        END
        ELSE
        BEGIN
            SET @remainingMinutes -= @availableMinutes;
            SET @current = DATEADD(DAY, 1, @dayStart);
        END;
    END;

    -- The guard only stops a broken timetable (for example every day off) from looping forever.
    RETURN @current;
END;
GO

/* ====================== 4. APPLY TO THE FEEDBACK SLA ====================== */

-- Default due date from the SLA, now in working hours. An explicit DueDate is still kept.
CREATE OR ALTER TRIGGER dbo.trg_Feedback_SetDueBySLA
ON dbo.FEEDBACK
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE f
    SET DueDate = CAST(dbo.fn_AddWorkingHours(f.CreatedTime, s.ResolveHours) AS DATE)
    FROM FEEDBACK f
    JOIN inserted i   ON i.FeedbackID = f.FeedbackID
    JOIN SLA_POLICY s ON s.Priority = f.Priority
    WHERE f.DueDate IS NULL;
END;
GO

-- Open feedback with its SLA clock (first response = first assignment), in working hours.
CREATE OR ALTER VIEW dbo.vw_FeedbackSla
AS
SELECT f.FeedbackID, f.CustomerID, k.CustomerName, f.Priority, f.FeedbackStatus,
       f.EmployeeID, n.FullName, f.CreatedTime, f.DueDate, f.FirstResponseTime, f.EscalationLevel,
       dbo.fn_AddWorkingHours(f.CreatedTime, s.FirstResponseHours) AS FirstResponseDueTime,
       CASE WHEN f.FirstResponseTime IS NULL
                 AND GETDATE() > dbo.fn_AddWorkingHours(f.CreatedTime, s.FirstResponseHours) THEN 1
            WHEN f.FirstResponseTime > dbo.fn_AddWorkingHours(f.CreatedTime, s.FirstResponseHours) THEN 1
            ELSE 0 END AS FirstResponseBreached,
       CASE WHEN f.DueDate < CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END AS IsOverdue,
       CASE WHEN f.DueDate IS NULL THEN NULL
            ELSE DATEDIFF(HOUR, GETDATE(), DATEADD(DAY, 1, CAST(f.DueDate AS DATETIME))) END AS HoursUntilDue
FROM FEEDBACK f
JOIN CUSTOMER k    ON k.CustomerID = f.CustomerID
JOIN SLA_POLICY s  ON s.Priority = f.Priority
LEFT JOIN EMPLOYEE n ON n.EmployeeID = f.EmployeeID
WHERE f.FeedbackStatus IN (N'New', N'InProgress');
GO
