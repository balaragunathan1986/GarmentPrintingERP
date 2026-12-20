IF COL_LENGTH('dbo.PurchaseReceipt_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.PurchaseReceipt_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_PurchaseReceipt_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.PurchaseReturn_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.PurchaseReturn_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_PurchaseReturn_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.PurchaseInvoice_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.PurchaseInvoice_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_PurchaseInvoice_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.JobOrder_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.JobOrder_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_JobOrder_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.Inward_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.Inward_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_Inward_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.Outward', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.Outward ADD PrintAttempts INT NOT NULL CONSTRAINT DF_Outward_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.Invoice_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.Invoice_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_Invoice_Master_PrintAttempts DEFAULT 0;
IF COL_LENGTH('dbo.Payment_Master', 'PrintAttempts') IS NULL
    ALTER TABLE dbo.Payment_Master ADD PrintAttempts INT NOT NULL CONSTRAINT DF_Payment_Master_PrintAttempts DEFAULT 0;
