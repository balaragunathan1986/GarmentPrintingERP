IF OBJECT_ID(N'dbo.InternalMemoReturn_Master', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InternalMemoReturn_Master
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_InternalMemoReturn_Master PRIMARY KEY,
        InternalMemoReturn_Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_InternalMemoReturn_Id DEFAULT NEWSEQUENTIALID(),
        InternalMemoReturn_Number VARCHAR(20) NOT NULL,
        InternalMemoReturn_Date DATETIME2(0) NULL,
        Reference_Number VARCHAR(20) NULL,
        Reference_Date DATETIME2(0) NULL,
        InternalMemo_Id UNIQUEIDENTIFIER NULL,
        Company_Id INT NULL,
        Unit_Id INT NULL,
        Unit_Or_Other CHAR(1) NULL,
        Supplier_Id UNIQUEIDENTIFIER NULL,
        Memo_Type VARCHAR(20) NOT NULL CONSTRAINT DF_InternalMemoReturn_Master_Memo_Type DEFAULT (''),
        Remarks NVARCHAR(1500) NULL,
        Vehicle_No VARCHAR(25) NULL,
        CreatedBy INT NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_InternalMemoReturn_Master_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedBy VARCHAR(100) NULL,
        UpdatedAt DATETIME2(0) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_InternalMemoReturn_Master_IsActive DEFAULT (1),
        IsDeleted BIT NOT NULL CONSTRAINT DF_InternalMemoReturn_Master_IsDeleted DEFAULT (0),
        CONSTRAINT UQ_InternalMemoReturn_Master_Id UNIQUE (InternalMemoReturn_Id),
        CONSTRAINT UQ_InternalMemoReturn_Master_Number UNIQUE (InternalMemoReturn_Number),
        CONSTRAINT FK_InternalMemoReturn_Master_InternalMemo FOREIGN KEY (InternalMemo_Id) REFERENCES dbo.InternalMemo_Master (InternalMemo_Id),
        CONSTRAINT FK_InternalMemoReturn_Master_Company FOREIGN KEY (Company_Id) REFERENCES dbo.Company (Id),
        CONSTRAINT FK_InternalMemoReturn_Master_Supplier FOREIGN KEY (Supplier_Id) REFERENCES dbo.Supplier (Supplier_Id)
    );
    CREATE INDEX IX_InternalMemoReturn_Master_Date ON dbo.InternalMemoReturn_Master (InternalMemoReturn_Date);
    CREATE INDEX IX_InternalMemoReturn_Master_InternalMemo ON dbo.InternalMemoReturn_Master (InternalMemo_Id);
    CREATE INDEX IX_InternalMemoReturn_Master_Company ON dbo.InternalMemoReturn_Master (Company_Id);
    CREATE INDEX IX_InternalMemoReturn_Master_Supplier ON dbo.InternalMemoReturn_Master (Supplier_Id);
END;
GO

IF OBJECT_ID(N'dbo.InternalMemoReturn_Details', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InternalMemoReturn_Details
    (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_InternalMemoReturn_Details PRIMARY KEY,
        InternalMemoReturn_Details_Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_InternalMemoReturn_Details_Id DEFAULT NEWSEQUENTIALID(),
        InternalMemoReturn_Id UNIQUEIDENTIFIER NOT NULL,
        InternalMemo_Id UNIQUEIDENTIFIER NULL,
        InternalMemo_Details_Id UNIQUEIDENTIFIER NULL,
        Item_Id UNIQUEIDENTIFIER NULL,
        Color_Id UNIQUEIDENTIFIER NULL,
        Size_Id UNIQUEIDENTIFIER NULL,
        UOM_Id UNIQUEIDENTIFIER NULL,
        Quantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_InternalMemoReturn_Details_Quantity DEFAULT (0),
        Closed CHAR(1) NULL CONSTRAINT DF_InternalMemoReturn_Details_Closed DEFAULT ('N'),
        CreatedBy VARCHAR(100) NOT NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_InternalMemoReturn_Details_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedBy VARCHAR(100) NULL,
        UpdatedAt DATETIME2(0) NULL,
        CONSTRAINT UQ_InternalMemoReturn_Details_Id UNIQUE (InternalMemoReturn_Details_Id),
        CONSTRAINT FK_InternalMemoReturn_Details_Master FOREIGN KEY (InternalMemoReturn_Id) REFERENCES dbo.InternalMemoReturn_Master (InternalMemoReturn_Id),
        CONSTRAINT FK_InternalMemoReturn_Details_OriginalDetails FOREIGN KEY (InternalMemo_Details_Id) REFERENCES dbo.InternalMemo_Details (InternalMemo_Details_Id),
        CONSTRAINT FK_InternalMemoReturn_Details_Item FOREIGN KEY (Item_Id) REFERENCES dbo.Item (Item_Id),
        CONSTRAINT FK_InternalMemoReturn_Details_Color FOREIGN KEY (Color_Id) REFERENCES dbo.Color (Color_Id),
        CONSTRAINT FK_InternalMemoReturn_Details_Size FOREIGN KEY (Size_Id) REFERENCES dbo.Size (Size_Id),
        CONSTRAINT FK_InternalMemoReturn_Details_Uom FOREIGN KEY (UOM_Id) REFERENCES dbo.Unit_of_measurement (Uom_Id),
        CONSTRAINT CK_InternalMemoReturn_Details_Quantity CHECK (Quantity >= 0)
    );
    CREATE INDEX IX_InternalMemoReturn_Details_Master ON dbo.InternalMemoReturn_Details (InternalMemoReturn_Id);
    CREATE INDEX IX_InternalMemoReturn_Details_OriginalDetails ON dbo.InternalMemoReturn_Details (InternalMemo_Details_Id);
    CREATE INDEX IX_InternalMemoReturn_Details_Item ON dbo.InternalMemoReturn_Details (Item_Id);
    CREATE INDEX IX_InternalMemoReturn_Details_Color ON dbo.InternalMemoReturn_Details (Color_Id);
    CREATE INDEX IX_InternalMemoReturn_Details_Size ON dbo.InternalMemoReturn_Details (Size_Id);
END;
GO
