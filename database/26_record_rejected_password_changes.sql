/*=====================================================================
  Bastion - Rejected password changes (26 of 26)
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
    24. 24_record_expired_sessions.sql
    25. 25_record_outdated_clients.sql
    26. 26_record_rejected_password_changes.sql      <- this file

  Corrective script: a password change that the server turns down after
  the right current password leaves its own result in the access log,
  PASSWORD_CHANGE_REJECTED (CU-04 POST-05). The script only allows the
  value and changes no rows. Every step checks whether it already ran,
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

IF OBJECT_ID(N'dbo.CK_AccessLog_Result', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_AccessLog_Result')) NOT LIKE N'%PASSWORD[_]CHANGE[_]REJECTED%'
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
    'SESSION_EXPIRED',
    'CLIENT_OUTDATED',
    'PASSWORD_CHANGE_REJECTED'));
GO
