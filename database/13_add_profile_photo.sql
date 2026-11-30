/*=====================================================================
  Bastion - Profile photo (13 of 13)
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
    13. 13_add_profile_photo.sql            <- this file

  Additive script: a player can show a photo in place of the icon
  (CU-07, D-130a). The server keeps the photo in a folder and the
  account keeps only the file name, a name the server makes up. The
  icon stays saved, so an account without a photo shows its icon. The
  step checks whether it already ran, so the script can be run again.

  Run it with an administration account.

  Contents:
     1. Account photo file name
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.Account', N'PhotoFileName') IS NULL
    ALTER TABLE dbo.Account ADD PhotoFileName VARCHAR(36) NULL;  -- Server made name; NULL shows the icon (D-130a).
GO
