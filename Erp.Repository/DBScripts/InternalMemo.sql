IF OBJECT_ID(N'dbo.InternalMemo_Master', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InternalMemo_Master
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_InternalMemo_Master PRIMARY KEY,
        InternalMemo_Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Internal_Memo_Id DEFAULT NEWSEQUENTIALID(),
        InternalMemo_Number VARCHAR(20) NOT NULL,
        InternalMemo_Date DATETIME2(0) NULL,
        Reference_Number VARCHAR(50) NULL,
        Reference_Date DATETIME2(0) NULL,
        Company_Id INT NULL,
        Unit_Or_Other CHAR(1) NULL,
        Remarks NVARCHAR(1500) NULL,
        Vehicle_No VARCHAR(25) NOT NULL CONSTRAINT DF_Internal_Memo_Master_Vehicle_No DEFAULT (''),
        Return_Or_No CHAR(1) NULL CONSTRAINT DF_Internal_Memo_Master_Return_Or_No DEFAULT ('N'),
        Return_Date DATETIME2(0) NULL,
        Requester_Id INT NULL,
        CreatedBy INT NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Internal_Memo_Master_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedBy VARCHAR(100) NULL,
        UpdatedAt DATETIME2(0) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Internal_Memo_Master_IsActive DEFAULT (1),
        IsDeleted BIT NOT NULL CONSTRAINT DF_Internal_Memo_Master_IsDeleted DEFAULT (0),
        CONSTRAINT UQ_Internal_Memo_Master_Id UNIQUE (InternalMemo_Id),
        CONSTRAINT UQ_Internal_Memo_Master_Number UNIQUE (InternalMemo_Number),
        CONSTRAINT FK_Internal_Memo_Master_Company FOREIGN KEY (Company_Id) REFERENCES dbo.Company (Id)
    );
    CREATE INDEX IX_Internal_Memo_Master_Date ON dbo.InternalMemo_Master (InternalMemo_Date);
    CREATE INDEX IX_Internal_Memo_Master_Company ON dbo.InternalMemo_Master (Company_Id);
    CREATE INDEX IX_Internal_Memo_Master_Reference ON dbo.InternalMemo_Master (Reference_Number);
END;
GO

IF OBJECT_ID(N'dbo.InternalMemo_Details', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InternalMemo_Details
    (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Internal_Memo_Details PRIMARY KEY,
        InternalMemo_Details_Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Internal_Memo_Details_Id DEFAULT NEWSEQUENTIALID(),
        InternalMemo_Id UNIQUEIDENTIFIER NOT NULL,
        Item_Id UNIQUEIDENTIFIER NULL,
        Color_Id UNIQUEIDENTIFIER NULL,
        Size_Id UNIQUEIDENTIFIER NULL,
        UOM_Id UNIQUEIDENTIFIER NULL,
        Quantity DECIMAL(18,3) NULL CONSTRAINT DF_Internal_Memo_Details_Quantity DEFAULT (0),
        Item_Remarks NVARCHAR(100) NULL,
        CreatedBy VARCHAR(100) NOT NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Internal_Memo_Details_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedBy VARCHAR(100) NULL,
        UpdatedAt DATETIME2(0) NULL,
        CONSTRAINT UQ_Internal_Memo_Details_Id UNIQUE (InternalMemo_Details_Id),
        CONSTRAINT FK_Internal_Memo_Details_Master FOREIGN KEY (InternalMemo_Id) REFERENCES dbo.InternalMemo_Master (InternalMemo_Id),
        CONSTRAINT FK_Internal_Memo_Details_Item FOREIGN KEY (Item_Id) REFERENCES dbo.Item (Item_Id),
        CONSTRAINT FK_Internal_Memo_Details_Color FOREIGN KEY (Color_Id) REFERENCES dbo.Color (Color_Id),
        CONSTRAINT FK_Internal_Memo_Details_Size FOREIGN KEY (Size_Id) REFERENCES dbo.Size (Size_Id),
        CONSTRAINT FK_Internal_Memo_Details_Uom FOREIGN KEY (UOM_Id) REFERENCES dbo.Unit_of_measurement (Uom_Id),
        CONSTRAINT CK_Internal_Memo_Details_Quantity CHECK (Quantity IS NULL OR Quantity >= 0)
    );
    CREATE INDEX IX_Internal_Memo_Details_Internal_Memo ON dbo.InternalMemo_Details (InternalMemo_Id);
    CREATE INDEX IX_Internal_Memo_Details_Item ON dbo.InternalMemo_Details (Item_Id);
    CREATE INDEX IX_Internal_Memo_Details_Color ON dbo.InternalMemo_Details (Color_Id);
    CREATE INDEX IX_Internal_Memo_Details_Size ON dbo.InternalMemo_Details (Size_Id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Application_Menus WHERE Menu_Name = 'menuInternalMemo')
    INSERT INTO dbo.Application_Menus (Menu_Id, Menu_Name, Description, IsEnable)
    VALUES (NEWID(), 'menuInternalMemo', 'Internal Memo', 0);
GO

INSERT INTO dbo.User_Menu_Rights (Menu_Id, Role_Id, Menu_Name, Description, IsEnable, CreatedBy, CreatedAt)
SELECT menu.Menu_Id, roles.Role_Id, menu.Menu_Name, menu.Description, 0, 'System', GETDATE()
FROM dbo.Application_Menus AS menu
CROSS JOIN (SELECT DISTINCT Role_Id FROM dbo.User_Menu_Rights) AS roles
WHERE menu.Menu_Name = 'menuInternalMemo'
  AND NOT EXISTS (
      SELECT 1 FROM dbo.User_Menu_Rights AS existing
      WHERE existing.Role_Id = roles.Role_Id AND existing.Menu_Name = menu.Menu_Name
  );
GO
