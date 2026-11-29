/*=====================================================================
  Bastion - Matches without a pending-close state (11 of 11)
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
    11. 11_remove_pending_close.sql   <- this file

  Corrective script: a match is either IN_PROGRESS or FINISHED. When
  the closure of a match cannot be saved, the game server keeps the
  result in memory and tries again instead of marking the match as
  PENDING_CLOSE, so the two constraints that allowed that state are
  rebuilt without it. The script stops if a match is still in that
  state, because nothing knows how to close it. Every step checks
  whether it already ran, so the script can be run again.

  Run it with an administration account.

  Contents:
     1. Stop if a match is still pending its closure
     2. Status constraint without PENDING_CLOSE
     3. Closure constraint without PENDING_CLOSE
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.Match WHERE Status = 'PENDING_CLOSE')
    THROW 50011, 'A match is still PENDING_CLOSE; close it by hand before running this script.', 1;
GO

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Match')
        AND name = N'CK_Match_Status'
        AND definition LIKE N'%PENDING[_]CLOSE%')
    ALTER TABLE dbo.Match DROP CONSTRAINT CK_Match_Status;
GO

IF OBJECT_ID(N'dbo.CK_Match_Status', N'C') IS NULL
    ALTER TABLE dbo.Match ADD CONSTRAINT CK_Match_Status CHECK (Status IN ('IN_PROGRESS','FINISHED'));
GO

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Match')
        AND name = N'CK_Match_Closure'
        AND definition LIKE N'%PENDING[_]CLOSE%')
    ALTER TABLE dbo.Match DROP CONSTRAINT CK_Match_Closure;
GO

IF OBJECT_ID(N'dbo.CK_Match_Closure', N'C') IS NULL
    ALTER TABLE dbo.Match ADD CONSTRAINT CK_Match_Closure CHECK (
        (Status = 'IN_PROGRESS' AND EndedAt IS NULL AND EndReason IS NULL)
        OR (Status = 'FINISHED' AND EndedAt IS NOT NULL AND EndReason IS NOT NULL));
GO
