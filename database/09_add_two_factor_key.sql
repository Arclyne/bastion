/*=====================================================================
  Bastion - Authenticator key of the second factor (9 of 9)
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
     9. 09_add_two_factor_key.sql   <- this file

  Additive script: the second factor is a code of an authenticator app
  such as Google Authenticator, which the player links by scanning a QR
  code (CU-05). The server keeps the key of that app encrypted, and the
  last thirty-second step it accepted so the same code is never
  accepted twice. An account marked with the second factor but without
  a key cannot produce codes, so the mark is cleared; the player turns
  it on again from the game. A constraint then keeps the mark and the
  key together. Every step checks whether it already ran, so the
  script can be run again.

  Run it with an administration account.

  Contents:
     1. Account columns for the key and the last accepted step
     2. Accounts marked with the second factor but without a key
     3. Constraint: the second factor needs its key
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.Account', N'TwoFactorSecret') IS NULL
    ALTER TABLE dbo.Account ADD TwoFactorSecret VARBINARY(48) NULL;  -- Key of the authenticator app encrypted with AES-GCM: nonce, tag and the 20-byte key; never in plain text.
GO

IF COL_LENGTH(N'dbo.Account', N'LastTwoFactorTimeStep') IS NULL
    ALTER TABLE dbo.Account ADD LastTwoFactorTimeStep BIGINT NULL;  -- Last thirty-second step whose code was accepted; a code of that step or an earlier one is turned down (CU-01 RN-09).
GO

UPDATE dbo.Account
SET IsTwoFactorEnabled = 0
WHERE IsTwoFactorEnabled = 1
  AND TwoFactorSecret IS NULL;
GO

IF OBJECT_ID(N'dbo.CK_Account_TwoFactorSecret', N'C') IS NULL
    ALTER TABLE dbo.Account ADD CONSTRAINT CK_Account_TwoFactorSecret CHECK (
        IsTwoFactorEnabled = 0 OR TwoFactorSecret IS NOT NULL);
GO
