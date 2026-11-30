/*=====================================================================
  Bastion - Objects outside the scope (16 of 16)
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
    16. 16_remove_out_of_scope.sql        <- this file

  Corrective script: removes what belongs to desirable requirements
  that are outside the scope and that no code uses (SAD R-09):
  muting and blocking players (DES-10), appeals, the device name of a
  session (DES-04), changing the email, the throttle of password
  recovery, and the room, spectator and global chat channels. Room
  chat lives in the game server's memory. Rows of the test data that
  use a removed value are deleted first. Every step checks whether it
  already ran, so the script can be run again.

  Run it with an administration account.

  Contents:
     1. Procedures
     2. Tables
     3. Session device name
     4. Account recovery throttle
     5. Email-change codes
     6. Room, spectator and global messages
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/*---------------------------------------------------------------------
  1. Procedures
---------------------------------------------------------------------*/

DROP PROCEDURE IF EXISTS dbo.usp_Mute_Delete;
DROP PROCEDURE IF EXISTS dbo.usp_Block_Apply;
DROP PROCEDURE IF EXISTS dbo.usp_Block_Delete;
DROP PROCEDURE IF EXISTS dbo.usp_Room_Close;
GO

/*---------------------------------------------------------------------
  2. Tables
  No foreign key points to them; Appeal points to Sanction, which stays.
---------------------------------------------------------------------*/

DROP TABLE IF EXISTS dbo.Appeal;
DROP TABLE IF EXISTS dbo.Mute;
DROP TABLE IF EXISTS dbo.Block;
GO

/*---------------------------------------------------------------------
  3. Session device name
---------------------------------------------------------------------*/

IF COL_LENGTH(N'dbo.Session', N'DeviceName') IS NOT NULL
    ALTER TABLE dbo.Session DROP COLUMN DeviceName;
GO

/*---------------------------------------------------------------------
  4. Account recovery throttle
---------------------------------------------------------------------*/

IF COL_LENGTH(N'dbo.Account', N'LastRecoverySentAt') IS NOT NULL
    ALTER TABLE dbo.Account DROP COLUMN LastRecoverySentAt;
GO

/*---------------------------------------------------------------------
  5. Email-change codes
  The purpose check is rebuilt without EMAIL_CHANGE and without the
  target email, and the unique link index, which only covered
  email-change links, is dropped.
---------------------------------------------------------------------*/

IF COL_LENGTH(N'dbo.VerificationCode', N'TargetEmail') IS NOT NULL
    DELETE FROM dbo.VerificationCode WHERE Purpose = 'EMAIL_CHANGE';
GO

DROP INDEX IF EXISTS UX_VerificationCode_Link ON dbo.VerificationCode;
GO

IF OBJECT_ID(N'dbo.CK_VerificationCode_Purpose', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_VerificationCode_Purpose')) LIKE N'%EMAIL[_]CHANGE%'
    ALTER TABLE dbo.VerificationCode DROP CONSTRAINT CK_VerificationCode_Purpose;
GO

IF COL_LENGTH(N'dbo.VerificationCode', N'TargetEmail') IS NOT NULL
    ALTER TABLE dbo.VerificationCode DROP COLUMN TargetEmail;
GO

IF OBJECT_ID(N'dbo.CK_VerificationCode_Purpose', N'C') IS NULL
    ALTER TABLE dbo.VerificationCode ADD CONSTRAINT CK_VerificationCode_Purpose CHECK (Purpose IN ('REGISTRATION','PASSWORD_RESET','TWO_FACTOR'));
GO

/*---------------------------------------------------------------------
  6. Room, spectator and global messages
  Only match and private messages are stored. The channel check and the
  channel index are rebuilt without the room.
---------------------------------------------------------------------*/

IF COL_LENGTH(N'dbo.Message', N'RoomId') IS NOT NULL
    DELETE FROM dbo.Message WHERE Channel IN ('ROOM','SPECTATORS','GLOBAL');
GO

IF OBJECT_ID(N'dbo.CK_Message_Channel', N'C') IS NOT NULL
   AND OBJECT_DEFINITION(OBJECT_ID(N'dbo.CK_Message_Channel')) LIKE N'%RoomId%'
    ALTER TABLE dbo.Message DROP CONSTRAINT CK_Message_Channel;
GO

IF OBJECT_ID(N'dbo.FK_Message_Room', N'F') IS NOT NULL
    ALTER TABLE dbo.Message DROP CONSTRAINT FK_Message_Room;
GO

IF EXISTS (
    SELECT 1
    FROM sys.index_columns AS ic
    JOIN sys.indexes AS i ON i.object_id = ic.object_id AND i.index_id = ic.index_id
    WHERE i.object_id = OBJECT_ID(N'dbo.Message')
        AND i.name = N'IX_Message_Channel'
        AND COL_NAME(ic.object_id, ic.column_id) = N'RoomId')
    DROP INDEX IX_Message_Channel ON dbo.Message;
GO

IF COL_LENGTH(N'dbo.Message', N'RoomId') IS NOT NULL
    ALTER TABLE dbo.Message DROP COLUMN RoomId;
GO

IF OBJECT_ID(N'dbo.CK_Message_Channel', N'C') IS NULL
    ALTER TABLE dbo.Message ADD CONSTRAINT CK_Message_Channel CHECK (
        (Channel = 'MATCH' AND MatchId IS NOT NULL AND RecipientId IS NULL)
        OR (Channel = 'FRIENDS' AND MatchId IS NULL
            AND RecipientId IS NOT NULL AND RecipientId <> AuthorId));  -- A match message belongs to its match; a private message has a recipient other than its author.
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Message') AND name = N'IX_Message_Channel')
    CREATE INDEX IX_Message_Channel ON dbo.Message (Channel, MatchId, SentAt);
GO

-- Each query must return the value its comment states.
-- 16.1 Removed objects that remain: 0 rows.
SELECT name
FROM sys.objects
WHERE object_id IN (
    OBJECT_ID(N'dbo.Mute'), OBJECT_ID(N'dbo.Block'), OBJECT_ID(N'dbo.Appeal'),
    OBJECT_ID(N'dbo.usp_Mute_Delete'), OBJECT_ID(N'dbo.usp_Block_Apply'),
    OBJECT_ID(N'dbo.usp_Block_Delete'), OBJECT_ID(N'dbo.usp_Room_Close'));

-- 16.2 Removed columns that remain: 0 rows.
SELECT OBJECT_NAME(object_id) AS TableName, name AS ColumnName
FROM sys.columns
WHERE (object_id = OBJECT_ID(N'dbo.Session') AND name = N'DeviceName')
   OR (object_id = OBJECT_ID(N'dbo.Account') AND name = N'LastRecoverySentAt')
   OR (object_id = OBJECT_ID(N'dbo.VerificationCode') AND name = N'TargetEmail')
   OR (object_id = OBJECT_ID(N'dbo.Message') AND name = N'RoomId');

-- 16.3 Messages per channel: only MATCH and FRIENDS.
SELECT Channel, COUNT(*) AS Messages
FROM dbo.Message
GROUP BY Channel
ORDER BY Channel;
GO
