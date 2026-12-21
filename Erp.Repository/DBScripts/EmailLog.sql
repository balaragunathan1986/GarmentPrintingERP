IF OBJECT_ID(N'dbo.Email_Log', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Email_Log]
    (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Email_Id] UNIQUEIDENTIFIER NOT NULL,
        [Company_Id] INT NOT NULL,
        [Document_Type] NVARCHAR(30) NOT NULL,
        [Document_Id] UNIQUEIDENTIFIER NOT NULL,
        [Document_Number] NVARCHAR(30) NOT NULL,
        [From_Email] NVARCHAR(250) NOT NULL,
        [To_Email] NVARCHAR(250) NOT NULL,
        [CC_Email] NVARCHAR(250) NULL,
        [BCC_Email] NVARCHAR(250) NULL,
        [Subject] NVARCHAR(250) NOT NULL,
        [Email_Body] NVARCHAR(MAX) NULL,
        [IsBodyHtml] BIT NOT NULL CONSTRAINT [DF_Email_Log_IsBodyHtml] DEFAULT 0,
        [Attachment_Name] NVARCHAR(500) NULL,
        [Email_Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_Email_Log_Email_Status] DEFAULT 'Pending',
        [SentAt] DATETIME2 NULL,
        [Error_Message] NVARCHAR(1000) NULL,
        [Retry_Count] INT NOT NULL CONSTRAINT [DF_Email_Log_Retry_Count] DEFAULT 0,
        [CreatedBy] NVARCHAR(100) NOT NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_Email_Log_CreatedAt] DEFAULT GETDATE(),
        [UpdatedBy] NVARCHAR(100) NULL,
        [UpdatedAt] DATETIME2 NULL,
        CONSTRAINT [PK_Email_Log] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [UQ_Email_Log_Email_Id] UNIQUE ([Email_Id]),
        CONSTRAINT [FK_Email_Log_Company] FOREIGN KEY ([Company_Id]) REFERENCES [dbo].[Company]([Id]),
        CONSTRAINT [CK_Email_Log_Email_Status] CHECK ([Email_Status] IN ('Pending', 'Sent', 'Failed'))
    );
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Email_Log_Document'
      AND object_id = OBJECT_ID(N'dbo.Email_Log')
)
BEGIN
    CREATE INDEX [IX_Email_Log_Document]
        ON [dbo].[Email_Log] ([Company_Id], [Document_Type], [Document_Id], [CreatedAt] DESC);
END;
GO
