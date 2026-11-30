/*=====================================================================
  Bastion - Player reports and automatic strikes (15 of 15)
  Engine: SQL Server 2019 or later (CON-04).

  Run order:
     1. 01_create_database.sql
     2. 02_create_tables.sql
     3. 03_insert_test_data.sql
     4. 04_insert_leaderboard_demo.sql
     5. 05_create_friends.sql
     6. 06_insert_chat_test_data.sql
     7. 07_create_private_messages.sql
     8. 08_add_turn_clock.sql
     9. 09_add_two_factor_key.sql
    10. 10_allow_repeated_registration_codes.sql
    11. 11_remove_pending_close.sql
    12. 12_add_profile_icon_and_links.sql
    13. 13_add_profile_photo.sql
    14. 14_add_guest_numbers.sql
    15. 15_report_players.sql              <- this file

  Moderation by strikes, without moderators (REQ D-26, CU-27): three
  different players with pending reports against the same player give
  that player a strike, which the server applies on its own. The tables
  came from the version with moderators, so this script:
     - leaves Report with two states, PENDING and ATTENDED, drops the
       moderator columns and adds the room the evidence comes from
       (CU-27 RN-01, RN-09) and the sanction that attended it (RN-10);
     - drops the moderator and the single report from Sanction, since
       a strike has no moderator and gathers several reports, and
       derives SanctionType from EndedAt so the two cannot disagree;
     - lets ModerationLog record an action of the server itself, with
       no moderator.
  Existing rows are kept: reports already resolved become ATTENDED and
  point to the last sanction that named them; reports in review go
  back to PENDING. Every step checks whether it already ran, so the
  script can be run again.

  Run it with an administration account.

  Contents:
     1. Report
     2. Sanction
     3. ModerationLog
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/*---------------------------------------------------------------------
  1. Report
---------------------------------------------------------------------*/
IF COL_LENGTH(N'dbo.Report', N'SanctionId') IS NULL
    ALTER TABLE dbo.Report ADD
        RoomId     INT NULL,  -- Room the evidence comes from, if attached; both players had a seat in it (CU-27 RN-09).
        SanctionId INT NULL;  -- Strike that attended the report (CU-27 RN-10).
GO

IF COL_LENGTH(N'dbo.Report', N'ModeratorId') IS NOT NULL
BEGIN
    -- The single report of each old sanction becomes the sanction of that report; the last one wins.
    EXEC (N'
        UPDATE r
        SET SanctionId = s.SanctionId
        FROM dbo.Report AS r
        CROSS APPLY (SELECT MAX(SanctionId) AS SanctionId FROM dbo.Sanction WHERE ReportId = r.ReportId) AS s
        WHERE s.SanctionId IS NOT NULL;');

    ALTER TABLE dbo.Report DROP CONSTRAINT CK_Report_Status;
    ALTER TABLE dbo.Report DROP CONSTRAINT FK_Report_Moderator;
    DROP INDEX IX_Report_Queue ON dbo.Report;

    EXEC (N'
        UPDATE dbo.Report
        SET Status = CASE WHEN Status IN (''RESOLVED_NO_SANCTION'', ''RESOLVED_SANCTIONED'') THEN ''ATTENDED'' ELSE ''PENDING'' END;
        UPDATE dbo.Report SET SanctionId = NULL WHERE Status = ''PENDING'';');

    ALTER TABLE dbo.Report DROP COLUMN ModeratorId, AssignedAt, ResolutionNote, ResolvedAt;
END
GO

IF OBJECT_ID(N'dbo.CK_Report_Status', N'C') IS NULL
    ALTER TABLE dbo.Report ADD
        CONSTRAINT FK_Report_Room FOREIGN KEY (RoomId) REFERENCES dbo.Room (RoomId),  -- 1:N | A room is the evidence of many reports.
        CONSTRAINT FK_Report_Sanction FOREIGN KEY (SanctionId) REFERENCES dbo.Sanction (SanctionId),  -- 1:N | A strike attends many reports (CU-27 RN-10).
        CONSTRAINT CK_Report_Evidence CHECK (MatchId IS NULL OR RoomId IS NULL),  -- The evidence is a match or a room, never both.
        CONSTRAINT CK_Report_Status CHECK (Status = 'ATTENDED' OR (Status = 'PENDING' AND SanctionId IS NULL));
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Report_Room' AND object_id = OBJECT_ID(N'dbo.Report'))
    CREATE UNIQUE INDEX UX_Report_Room ON dbo.Report (ReporterId, ReportedId, RoomId) WHERE RoomId IS NOT NULL;  -- The same player is not reported twice for the same room (CU-27 RN-03).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Report_Reported' AND object_id = OBJECT_ID(N'dbo.Report'))
    CREATE INDEX IX_Report_Reported ON dbo.Report (ReportedId, Status);  -- Pending reports of a player, read on every report (CU-27 RN-10).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Report_Reporter' AND object_id = OBJECT_ID(N'dbo.Report'))
    CREATE INDEX IX_Report_Reporter ON dbo.Report (ReporterId, SubmittedAt);  -- Reports a player sent in the period (CU-27 RN-06).
GO

/*---------------------------------------------------------------------
  2. Sanction
---------------------------------------------------------------------*/
IF COL_LENGTH(N'dbo.Sanction', N'ModeratorId') IS NOT NULL
BEGIN
    ALTER TABLE dbo.Sanction DROP CONSTRAINT CK_Sanction_Distinct;
    ALTER TABLE dbo.Sanction DROP CONSTRAINT FK_Sanction_Moderator;
    ALTER TABLE dbo.Sanction DROP CONSTRAINT FK_Sanction_Report;
    ALTER TABLE dbo.Sanction DROP COLUMN ModeratorId, ReportId;
END
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.Sanction'), N'SanctionType', 'IsComputed') = 0
BEGIN
    ALTER TABLE dbo.Sanction DROP CONSTRAINT CK_Sanction_SanctionType;
    ALTER TABLE dbo.Sanction DROP COLUMN SanctionType;
    ALTER TABLE dbo.Sanction ADD
        SanctionType AS (CASE WHEN EndedAt IS NULL THEN CAST('PERMANENT' AS VARCHAR(10)) ELSE CAST('TEMPORARY' AS VARCHAR(10)) END),  -- Computed: a sanction without an end is permanent (CU-27 RN-11).
        CONSTRAINT CK_Sanction_Period CHECK (EndedAt IS NULL OR EndedAt > StartedAt);
END
GO

/*---------------------------------------------------------------------
  3. ModerationLog
---------------------------------------------------------------------*/
IF COLUMNPROPERTY(OBJECT_ID(N'dbo.ModerationLog'), N'ModeratorId', 'AllowsNull') = 0
    ALTER TABLE dbo.ModerationLog ALTER COLUMN ModeratorId INT NULL;  -- Null when the server acted on its own, as with a strike (CU-27 FA-10).
GO
