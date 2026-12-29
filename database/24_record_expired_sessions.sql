/*=====================================================================
  Bastion - Expired sessions (24 of 24)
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
    21. 21_remove_unused_log_values.sql
    22. 22_add_email_codes.sql
    23. 23_count_failed_two_factor_codes.sql
    24. 24_record_expired_sessions.sql      <- this file

  Corrective script: a session that reaches its twenty-four hours is
  closed with its own reason, EXPIRED, and leaves its own result in the
  access log, SESSION_EXPIRED (CU-01 RN-17). The script only allows both
  values; the server closes the expired sessions, also the ones that
  are already in the table. Every step checks whether it already ran,
  so the script can be run again.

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

IF OBJECT_ID(N'dbo.CK_Session_CloseReason', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_Session_CloseReason')) NOT LIKE N'%EXPIRED%'
    ALTER TABLE dbo.Session DROP CONSTRAINT CK_Session_CloseReason;
GO

IF OBJECT_ID(N'dbo.CK_Session_CloseReason', N'C') IS NULL
    ALTER TABLE dbo.Session ADD CONSTRAINT CK_Session_CloseReason CHECK (CloseReason IN ('VOLUNTARY_LOGOUT','CREDENTIALS_CHANGED','SANCTION','EXPIRED'));
GO

IF OBJECT_ID(N'dbo.CK_AccessLog_Result', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_AccessLog_Result')) NOT LIKE N'%SESSION[_]EXPIRED%'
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
    'GUEST_CREATED',
    'LOGIN_EMAIL_CODE_SENT',
    'LOGIN_EMAIL_CODE_NOT_SENT',
    'LOGIN_EMAIL_CODE_REJECTED',
    'LOGIN_SUCCEEDED_BY_EMAIL',
    'REMOVAL_EMAIL_CODE_SENT',
    'REMOVAL_EMAIL_CODE_NOT_SENT',
    'REMOVAL_EMAIL_CODE_REJECTED',
    'TWO_FACTOR_DISABLED_BY_EMAIL',
    'SESSION_EXPIRED'));
GO
