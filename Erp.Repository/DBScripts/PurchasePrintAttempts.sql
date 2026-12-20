IF COL_LENGTH('dbo.Purchase_Master', 'PrintAttempts') IS NULL
BEGIN
    ALTER TABLE dbo.Purchase_Master
    ADD PrintAttempts INT NOT NULL
        CONSTRAINT DF_Purchase_Master_PrintAttempts DEFAULT 0;
END;
