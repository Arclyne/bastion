/*=====================================================================
  Bastion - Ended sanctions and lifted suspensions (17 of 17)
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
    15. 15_report_players.sql
    16. 16_remove_out_of_scope.sql
    17. 17_track_ended_sanctions.sql      <- this file

  A temporary sanction whose end already passed kept IsActive = 1,
  because IsActive only looked at RevokedAt. This script:
     - makes IsActive also look at EndedAt, so a sanction that ended
       is no longer active without any write;
     - lets ModerationLog record SUSPENSION_LIFTED, which the server
       writes on its own when a player logs in after the suspension
       ended (CU-27).
  Every step checks whether it already ran, so the script can be run
  again.

  Run it with an administration account.

  Contents:
     1. Sanction
     2. ModerationLog
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/*---------------------------------------------------------------------
  1. Sanction
---------------------------------------------------------------------*/
IF EXISTS (
    SELECT 1
    FROM sys.computed_columns
    WHERE object_id = OBJECT_ID(N'dbo.Sanction')
      AND name = N'IsActive'
      AND definition NOT LIKE N'%EndedAt%')
BEGIN
    ALTER TABLE dbo.Sanction DROP COLUMN IsActive;
    ALTER TABLE dbo.Sanction ADD
        IsActive AS (CASE WHEN RevokedAt IS NULL AND (EndedAt IS NULL OR EndedAt > SYSUTCDATETIME())
            THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END);  -- Computed: not revoked and not ended yet, so it is in effect right now.
END
GO

/*---------------------------------------------------------------------
  2. ModerationLog
---------------------------------------------------------------------*/
IF OBJECT_ID(N'dbo.CK_ModerationLog_Action', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_ModerationLog_Action')) NOT LIKE N'%SUSPENSION[_]LIFTED%'
    ALTER TABLE dbo.ModerationLog DROP CONSTRAINT CK_ModerationLog_Action;
GO

IF OBJECT_ID(N'dbo.CK_ModerationLog_Action', N'C') IS NULL
    ALTER TABLE dbo.ModerationLog ADD CONSTRAINT CK_ModerationLog_Action CHECK (Action IN ('REPORT_CLAIMED','REPORT_RELEASED',
        'REPORT_RESOLVED','SANCTION_APPLIED','SUSPENSION_LIFTED','APPEAL_RESOLVED','ROLE_GRANTED','ROLE_REVOKED','LOG_VIEWED',
        'UNAUTHORIZED_ATTEMPT'));
GO
