/*=====================================================================
  Bastion - Log values outside the scope (21 of 21)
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
    18. 18_remove_unused_close_reasons.sql
    19. 19_add_disconnection_end.sql
    20. 20_friend_request_delete_rows_affected.sql
    21. 21_remove_unused_log_values.sql      <- this file

  Corrective script: removes the moderation actions and the access
  results that the server does not know (SAD R-09). The server only
  records a sanction that it applies and a suspension that it lifts;
  claiming and resolving reports, appeals, roles and viewing the logs
  have no code. In the access log, password reset, email change,
  remote logout and account deletion have no code either. The server
  maps both columns to enumerations, so a row with any other value
  would fail to load; the test rows that use one are deleted first.
  Every step checks whether it already ran, so the script can be run
  again.

  Run it with an administration account, before starting a server
  built from this version.
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DELETE FROM dbo.ModerationLog WHERE Action NOT IN ('SANCTION_APPLIED','SUSPENSION_LIFTED');
GO

IF OBJECT_ID(N'dbo.CK_ModerationLog_Action', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_ModerationLog_Action')) LIKE N'%ROLE[_]GRANTED%'
    ALTER TABLE dbo.ModerationLog DROP CONSTRAINT CK_ModerationLog_Action;
GO

IF OBJECT_ID(N'dbo.CK_ModerationLog_Action', N'C') IS NULL
    ALTER TABLE dbo.ModerationLog ADD CONSTRAINT CK_ModerationLog_Action CHECK (Action IN ('SANCTION_APPLIED','SUSPENSION_LIFTED'));
GO

IF OBJECT_ID(N'dbo.CK_AccessLog_Result', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_AccessLog_Result')) LIKE N'%ACCOUNT[_]DELETED%'
    DELETE FROM dbo.AccessLog WHERE Result NOT IN (
    'LOGIN_SUCCEEDED',
    'ACCOUNT_NOT_FOUND',
    'ACCOUNT_LOCKED',
    'WRONG_PASSWORD',
    'ACCOUNT_PENDING',
    'ACCOUNT_SANCTIONED',
    'TWO_FACTOR_FAILED',
    'LOGIN_ABANDONED',
    'TWO_FACTOR_ENABLED',
    'TWO_FACTOR_DISABLED',
    'REGISTRATION_SUCCEEDED',
    'REGISTRATION_REJECTED',
    'REGISTRATION_MAIL_FAILED',
    'ACCOUNT_VERIFIED',
    'PASSWORD_CHANGED',
    'VOLUNTARY_LOGOUT',
    'GUEST_CREATED');
GO

IF OBJECT_ID(N'dbo.CK_AccessLog_Result', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_AccessLog_Result')) LIKE N'%ACCOUNT[_]DELETED%'
    ALTER TABLE dbo.AccessLog DROP CONSTRAINT CK_AccessLog_Result;
GO

IF OBJECT_ID(N'dbo.CK_AccessLog_Result', N'C') IS NULL
    ALTER TABLE dbo.AccessLog ADD CONSTRAINT CK_AccessLog_Result CHECK (Result IN (
    'LOGIN_SUCCEEDED',
    'ACCOUNT_NOT_FOUND',
    'ACCOUNT_LOCKED',
    'WRONG_PASSWORD',
    'ACCOUNT_PENDING',
    'ACCOUNT_SANCTIONED',
    'TWO_FACTOR_FAILED',
    'LOGIN_ABANDONED',
    'TWO_FACTOR_ENABLED',
    'TWO_FACTOR_DISABLED',
    'REGISTRATION_SUCCEEDED',
    'REGISTRATION_REJECTED',
    'REGISTRATION_MAIL_FAILED',
    'ACCOUNT_VERIFIED',
    'PASSWORD_CHANGED',
    'VOLUNTARY_LOGOUT',
    'GUEST_CREATED'));
GO
