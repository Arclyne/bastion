/*=====================================================================
  Bastion - Matches decided after a disconnection (19 of 19)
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
    19. 19_add_disconnection_end.sql      <- this file

  Corrective script: a match whose player does not come back within the
  return delay ends as DISCONNECTION. The game server decides it with
  the shortest path to the goal and it changes no elo. The two end
  reason constraints are rebuilt with the new value. Every step checks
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

IF OBJECT_ID(N'dbo.CK_Match_EndReason', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_Match_EndReason')) NOT LIKE N'%DISCONNECTION%'
    ALTER TABLE dbo.Match DROP CONSTRAINT CK_Match_EndReason;
GO

IF OBJECT_ID(N'dbo.CK_Match_EndReason', N'C') IS NULL
    ALTER TABLE dbo.Match ADD CONSTRAINT CK_Match_EndReason
        CHECK (EndReason IN ('GOAL','TIMEOUT','RESIGNATION','DRAW','ABANDONMENT','DISCONNECTION'));
GO

IF OBJECT_ID(N'dbo.CK_Participation_EndReason', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_Participation_EndReason')) NOT LIKE N'%DISCONNECTION%'
    ALTER TABLE dbo.Participation DROP CONSTRAINT CK_Participation_EndReason;
GO

IF OBJECT_ID(N'dbo.CK_Participation_EndReason', N'C') IS NULL
    ALTER TABLE dbo.Participation ADD CONSTRAINT CK_Participation_EndReason
        CHECK (EndReason IN ('GOAL','TIMEOUT','RESIGNATION','ABANDONMENT','DISCONNECTION'));
GO
