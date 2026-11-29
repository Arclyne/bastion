/*=====================================================================
  Bastion - Repeated registration codes (10 of 10)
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
    10. 10_allow_repeated_registration_codes.sql   <- this file

  Corrective script: UX_VerificationCode_Link made the hash of every
  REGISTRATION code unique in the whole table, because the sign-up
  was planned as an email link. CU-02 settled on a six-digit code the
  player types (FN 26), so two accounts can receive the same code and
  the second insert failed. This script keeps the unique hash only for
  EMAIL_CHANGE, which still identifies a single code. Every step
  checks whether it already ran, so the script can be run again.

  Run it with an administration account.

  Contents:
     1. Unique hash only for email-change links
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.VerificationCode')
        AND name = N'UX_VerificationCode_Link'
        AND filter_definition LIKE N'%REGISTRATION%')
    DROP INDEX UX_VerificationCode_Link ON dbo.VerificationCode;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.VerificationCode')
        AND name = N'UX_VerificationCode_Link')
    CREATE UNIQUE INDEX UX_VerificationCode_Link ON dbo.VerificationCode (CodeHash) WHERE Purpose = 'EMAIL_CHANGE';  -- An email-change link identifies a single code; a typed sign-up code may repeat across accounts (CU-02 FN 26).
GO
