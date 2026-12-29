/*=====================================================================
  Bastion - Failed second-factor codes per account (23 of 23)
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
    23. 23_count_failed_two_factor_codes.sql      <- this file

  Corrective script: the wrong second-factor codes are counted on the
  account and not only on each sign-in step, so starting the sign-in
  again does not give new attempts (CU-01 RN-09). Every step checks
  whether it already ran, so the script can be run again.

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

IF COL_LENGTH(N'dbo.Account', N'FailedTwoFactorCodeCount') IS NULL
    ALTER TABLE dbo.Account ADD FailedTwoFactorCodeCount TINYINT NOT NULL
        CONSTRAINT DF_Account_FailedTwoFactorCodeCount DEFAULT (0);  -- Wrong second-factor codes since the last accepted one; three count as one failed sign-in.
GO

IF COL_LENGTH(N'dbo.Account', N'FailedTwoFactorCodesSince') IS NULL
    ALTER TABLE dbo.Account ADD FailedTwoFactorCodesSince DATETIME2(0) NULL;  -- Moment of the first of those codes, UTC; the count starts again after 24 hours.
GO
