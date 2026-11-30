/*=====================================================================
  Bastion - Profile icon and social links (12 of 12)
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
    12. 12_add_profile_icon_and_links.sql   <- this file

  Additive script: the profile shows one of the thirty-two predefined
  icons and up to four links to social networks (CU-07, CU-08). Every
  account starts with the first icon. Saving the profile replaces the
  links of the account, and the connection user cannot delete rows, so
  a procedure removes them. luis_quo gets the two links of the sample
  data of the requirements. Every step checks whether it already ran,
  so the script can be run again.

  Run it with an administration account.

  Contents:
     1. Account icon
     2. SocialLink table
     3. Procedure that removes the links of an account
     4. Links of luis_quo
=====================================================================*/

USE Bastion;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.Account', N'IconId') IS NULL
    ALTER TABLE dbo.Account ADD IconId TINYINT NOT NULL
        CONSTRAINT DF_Account_IconId DEFAULT (1);  -- One of the 32 predefined icons; every account starts with the first (CU-07 RN-06).
GO

IF OBJECT_ID(N'dbo.CK_Account_IconId', N'C') IS NULL
    ALTER TABLE dbo.Account ADD CONSTRAINT CK_Account_IconId CHECK (IconId BETWEEN 1 AND 32);
GO

IF OBJECT_ID(N'dbo.SocialLink', N'U') IS NULL
    CREATE TABLE dbo.SocialLink (
        SocialLinkId       INT IDENTITY(1,1) NOT NULL,
        AccountId          INT            NOT NULL,
        Position           TINYINT        NOT NULL,  -- Place in the profile, 1 to 4 (CU-07 RN-02).
        Url                NVARCHAR(500)  NOT NULL,  -- Full web address; link shorteners are rejected (CU-07 RN-03).
        CONSTRAINT PK_SocialLink PRIMARY KEY (SocialLinkId),
        CONSTRAINT UQ_SocialLink_Position UNIQUE (AccountId, Position),  -- With the position check, at most four links per account (CU-07 RN-02).
        CONSTRAINT FK_SocialLink_Account FOREIGN KEY (AccountId) REFERENCES dbo.Account (AccountId),
        CONSTRAINT CK_SocialLink_Position CHECK (Position BETWEEN 1 AND 4)
    );
GO

CREATE OR ALTER PROCEDURE dbo.usp_SocialLink_DeleteByAccount
    @AccountId INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.SocialLink WHERE AccountId = @AccountId;
    SELECT @@ROWCOUNT AS DeletedRows;
END;
GO

INSERT INTO dbo.SocialLink (AccountId, Position, Url)
SELECT account.AccountId, sample.Position, sample.Url
FROM (VALUES
    (CAST(1 AS TINYINT), N'https://www.youtube.com/@luisquo'),
    (CAST(2 AS TINYINT), N'https://www.twitch.tv/luisquo')) AS sample (Position, Url)
JOIN dbo.Account AS account ON account.Nickname = N'luis_quo'
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.SocialLink AS existing
    WHERE existing.AccountId = account.AccountId
        AND existing.Position = sample.Position);
GO
