/*=====================================================================
  Bastion - Guest numbers (14 of 14)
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
    14. 14_add_guest_numbers.sql            <- this file

  Additive script: every guest account takes the next number of a
  sequence for its nickname, Guest#1, Guest#2 and so on; each client
  shows the word Guest in its own language (CU-03 RN-02). The sequence
  keeps counting across server restarts, two guests that enter at the
  same time never get the same number, and NO CACHE keeps an
  unexpected shutdown from skipping numbers. A number taken by an entry
  that fails is not reused. The step checks whether it already ran, so
  the script can be run again.

  Run it with an administration account.

  Contents:
     1. Guest number sequence
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.GuestNumber', N'SO') IS NULL
    CREATE SEQUENCE dbo.GuestNumber AS INT
        START WITH 1
        INCREMENT BY 1
        MINVALUE 1
        NO CYCLE
        NO CACHE;
GO
