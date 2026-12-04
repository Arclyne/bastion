/*=====================================================================
  Bastion - Unused close reasons and verification purposes (18 of 18)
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
    17. 17_track_ended_sanctions.sql
    18. 18_remove_unused_close_reasons.sql <- this file

  Corrective script: removes the values that belong to features outside
  the scope and that the server no longer knows (SAD R-09): closing a
  session from another device (DES-04), deleting the account and
  resetting a forgotten password. The server reads these columns as
  enumerations, so a row with a removed value would fail to load; the
  test rows that use one are deleted first. Every step checks whether
  it already ran, so the script can be run again.

  Run it with an administration account, before starting a server
  built from this version.

  Contents:
     1. Session close reasons
     2. Verification purposes
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/*---------------------------------------------------------------------
  1. Session close reasons
---------------------------------------------------------------------*/
DELETE FROM dbo.Session WHERE CloseReason IN ('REMOTE_LOGOUT','ACCOUNT_DELETED');
GO

IF OBJECT_ID(N'dbo.CK_Session_CloseReason', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_Session_CloseReason')) LIKE N'%REMOTE[_]LOGOUT%'
    ALTER TABLE dbo.Session DROP CONSTRAINT CK_Session_CloseReason;
GO

IF OBJECT_ID(N'dbo.CK_Session_CloseReason', N'C') IS NULL
    ALTER TABLE dbo.Session ADD CONSTRAINT CK_Session_CloseReason CHECK (CloseReason IN ('VOLUNTARY_LOGOUT','CREDENTIALS_CHANGED','SANCTION'));
GO

/*---------------------------------------------------------------------
  2. Verification purposes
---------------------------------------------------------------------*/
DELETE FROM dbo.VerificationCode WHERE Purpose = 'PASSWORD_RESET';
GO

IF OBJECT_ID(N'dbo.CK_VerificationCode_Purpose', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_VerificationCode_Purpose')) LIKE N'%PASSWORD[_]RESET%'
    ALTER TABLE dbo.VerificationCode DROP CONSTRAINT CK_VerificationCode_Purpose;
GO

IF OBJECT_ID(N'dbo.CK_VerificationCode_Purpose', N'C') IS NULL
    ALTER TABLE dbo.VerificationCode ADD CONSTRAINT CK_VerificationCode_Purpose CHECK (Purpose IN ('REGISTRATION','TWO_FACTOR'));
GO
