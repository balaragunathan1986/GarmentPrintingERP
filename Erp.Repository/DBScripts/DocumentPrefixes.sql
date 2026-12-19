IF OBJECT_ID(N'dbo.DocumentPrefix_Master', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DocumentPrefix_Master
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DocumentPrefix_Master PRIMARY KEY,
        Document_Name VARCHAR(100) NOT NULL CONSTRAINT UQ_DocumentPrefix_Master_Document_Name UNIQUE,
        Prefix CHAR(3) NOT NULL,
        CreatedBy VARCHAR(100) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_DocumentPrefix_Master_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedBy VARCHAR(100) NULL,
        UpdatedAt DATETIME2(0) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_DocumentPrefix_Master_IsActive DEFAULT (1),
        IsDeleted BIT NOT NULL CONSTRAINT DF_DocumentPrefix_Master_IsDeleted DEFAULT (0)
    );
    CREATE INDEX IX_DocumentPrefix_Master_Prefix ON dbo.DocumentPrefix_Master (Prefix);
    CREATE INDEX IX_DocumentPrefix_Master_Status ON dbo.DocumentPrefix_Master (IsActive, IsDeleted);
END;
GO

BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.CK_DocumentPrefix_Master_Prefix', N'C') IS NOT NULL
        ALTER TABLE dbo.DocumentPrefix_Master DROP CONSTRAINT CK_DocumentPrefix_Master_Prefix;
    ALTER TABLE dbo.DocumentPrefix_Master WITH CHECK ADD CONSTRAINT CK_DocumentPrefix_Master_Prefix
        CHECK (LEN(RTRIM(Prefix)) BETWEEN 2 AND 3
            AND RTRIM(Prefix) COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Z]%');
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

INSERT INTO dbo.DocumentPrefix_Master (Document_Name, Prefix, CreatedBy)
SELECT defaults.Document_Name, defaults.Prefix, 'System'
FROM (VALUES
    ('Job Receipt', 'JR'),
    ('Production Batch', 'PB'),
    ('Production Cost', 'PC'),
    ('Despatch', 'PD'),
    ('Payment Voucher', 'PV'),
    ('Billing', 'BL'),
    ('Billing Receipt', 'BR'),
    ('Wages', 'WG'),
    ('Quotation', 'QT'),
    ('Job Order', 'JO'),
    ('SampleJob Order', 'SO'),
    ('Issue', 'IS'),
    ('Inward', 'IW'),
    ('Outward', 'OW'),
    ('Invoice', 'IN'),
    ('Payment', 'PY'),
    ('Purchase', 'PU'),
    ('Purchase Receipt', 'GR')
) AS defaults(Document_Name, Prefix)
WHERE NOT EXISTS (SELECT 1 FROM dbo.DocumentPrefix_Master existing
                  WHERE LOWER(REPLACE(existing.Document_Name, ' ', '')) = LOWER(REPLACE(defaults.Document_Name, ' ', '')));
GO

IF NOT EXISTS (SELECT 1 FROM dbo.DocumentPrefix_Master WHERE LOWER(REPLACE(Document_Name, ' ', '')) = 'internalmemo')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.DocumentPrefix_Master WHERE RTRIM(Prefix) = 'IM' AND IsActive = 1 AND IsDeleted = 0)
        THROW 50000, 'Prefix IM is already in use. Assign a different prefix before adding Internal Memo.', 1;
    INSERT INTO dbo.DocumentPrefix_Master (Document_Name, Prefix, CreatedBy) VALUES ('Internal Memo', 'IM', 'System');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.DocumentPrefix_Master WHERE LOWER(REPLACE(Document_Name, ' ', '')) = 'internalmemoreturn')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.DocumentPrefix_Master WHERE RTRIM(Prefix) = 'IMR' AND IsActive = 1 AND IsDeleted = 0)
        THROW 50000, 'Prefix IMR is already in use. Assign a different prefix before adding Internal Memo Return.', 1;
    INSERT INTO dbo.DocumentPrefix_Master (Document_Name, Prefix, CreatedBy) VALUES ('Internal Memo Return', 'IMR', 'System');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Application_Menus WHERE Menu_Name = 'menuPrefix')
    INSERT INTO dbo.Application_Menus (Menu_Id, Menu_Name, Description, IsEnable)
    VALUES (NEWID(), 'menuPrefix', 'Prefix', 0);
GO

INSERT INTO dbo.User_Menu_Rights (Menu_Id, Role_Id, Menu_Name, Description, IsEnable, CreatedBy, CreatedAt)
SELECT menu.Menu_Id, roles.Role_Id, menu.Menu_Name, menu.Description, 0, 'System', GETDATE()
FROM dbo.Application_Menus menu
CROSS JOIN (SELECT DISTINCT Role_Id FROM dbo.User_Menu_Rights) roles
WHERE menu.Menu_Name = 'menuPrefix'
  AND NOT EXISTS (SELECT 1 FROM dbo.User_Menu_Rights existing
                  WHERE existing.Role_Id = roles.Role_Id AND existing.Menu_Name = menu.Menu_Name);
GO
