IF OBJECT_ID(N'dbo.Email_Settings', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Email_Settings]
    (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Email_Settings_Id] UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT [DF_Email_Settings_Email_Settings_Id] DEFAULT NEWID(),
        [Company_Id] INT NOT NULL,
        [Email_Name] NVARCHAR(100) NOT NULL,
        [From_Name] NVARCHAR(150) NOT NULL,
        [From_Email] NVARCHAR(250) NOT NULL,
        [ReplyTo_Name] NVARCHAR(150) NULL,
        [ReplyTo_Email] NVARCHAR(250) NULL,
        [SMTP_Host] NVARCHAR(250) NOT NULL,
        [SMTP_Port] INT NOT NULL CONSTRAINT [DF_Email_Settings_SMTP_Port] DEFAULT 465,
        [SMTP_Username] NVARCHAR(250) NOT NULL,
        [SMTP_Password] NVARCHAR(MAX) NOT NULL,
        [SMTP_Encryption] NVARCHAR(20) NOT NULL CONSTRAINT [DF_Email_Settings_SMTP_Encryption] DEFAULT 'SSL',
        [IMAP_Host] NVARCHAR(250) NULL,
        [IMAP_Port] INT NULL CONSTRAINT [DF_Email_Settings_IMAP_Port] DEFAULT 993,
        [IMAP_Username] NVARCHAR(250) NULL,
        [IMAP_Password] NVARCHAR(MAX) NULL,
        [IMAP_Encryption] NVARCHAR(20) NULL CONSTRAINT [DF_Email_Settings_IMAP_Encryption] DEFAULT 'SSL',
        [EnableOutgoingEmail] BIT NOT NULL CONSTRAINT [DF_Email_Settings_EnableOutgoingEmail] DEFAULT 1,
        [EnableIncomingEmail] BIT NOT NULL CONSTRAINT [DF_Email_Settings_EnableIncomingEmail] DEFAULT 0,
        [IsDefault] BIT NOT NULL CONSTRAINT [DF_Email_Settings_IsDefault] DEFAULT 0,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_Email_Settings_IsActive] DEFAULT 1,
        [CreatedBy] NVARCHAR(100) NOT NULL,
        [CreatedAt] DATETIME NULL CONSTRAINT [DF_Email_Settings_CreatedAt] DEFAULT GETDATE(),
        [UpdatedBy] NVARCHAR(100) NULL,
        [UpdatedAt] DATETIME NULL,
        [DeletedBy] NVARCHAR(100) NULL,
        [DeletedAt] DATETIME NULL,
        CONSTRAINT [PK_Email_Settings] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [UQ_Email_Settings_Id] UNIQUE ([Email_Settings_Id]),
        CONSTRAINT [FK_Email_Settings_Company]
            FOREIGN KEY ([Company_Id]) REFERENCES [dbo].[Company]([Id]),
        CONSTRAINT [CK_Email_Settings_SMTP_Port]
            CHECK ([SMTP_Port] BETWEEN 1 AND 65535),
        CONSTRAINT [CK_Email_Settings_IMAP_Port]
            CHECK ([IMAP_Port] IS NULL OR [IMAP_Port] BETWEEN 1 AND 65535)
    );
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = 'UX_Email_Settings_Default'
      AND object_id = OBJECT_ID('dbo.Email_Settings')
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX [UX_Email_Settings_Default]
        ON [dbo].[Email_Settings]([Company_Id])
        WHERE [IsDefault] = 1 AND [IsActive] = 1 AND [DeletedAt] IS NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = 'IX_Email_Settings_Company'
                 AND object_id = OBJECT_ID('dbo.Email_Settings'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Email_Settings_Company]
        ON [dbo].[Email_Settings]([Company_Id], [IsActive], [DeletedAt]);
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Application_Menus WHERE Menu_Name = 'menuEmailConfiguration')
    INSERT INTO dbo.Application_Menus (Menu_Id, Menu_Name, Description, IsEnable)
    VALUES (NEWID(), 'menuEmailConfiguration', 'Email Configuration', 0);
GO

INSERT INTO dbo.User_Menu_Rights
    (Menu_Id, Role_Id, Menu_Name, Description, IsEnable, CreatedBy, CreatedAt)
SELECT menu.Menu_Id, role.Role_Id, menu.Menu_Name, menu.Description, 0, 'System', GETDATE()
FROM dbo.Application_Menus menu
CROSS JOIN dbo.AspNetRoles roles
WHERE menu.Menu_Name = 'menuEmailConfiguration'
  AND NOT EXISTS
  (
      SELECT 1 FROM dbo.User_Menu_Rights existing
      WHERE existing.Role_Id = roles.Role_Id
        AND existing.Menu_Name = menu.Menu_Name
  );
GO
